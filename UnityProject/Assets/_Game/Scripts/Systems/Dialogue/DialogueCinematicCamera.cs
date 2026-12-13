using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;

namespace Zaomeng.Systems.Dialogue
{
    /// <summary>
    /// 《忆西游》L1 电影正反打对话机位导演（零修改主脑 ThirdPersonCamera）：
    /// - [DefaultExecutionOrder(975)] 在对话打开期间接管 Camera.main；
    /// - 平滑推近至 3/4 过肩电影构图（FOV 40°），并随说话者（悟空 ↔ NPC）自动优雅切换正反打机位；
    /// - 内置球形防穿模射线（SphereCast），山岩柱壁前自动贴壁回收零穿墙；
    /// - 附带极克制的 URP 瞬态浅景深（DepthOfField）虚化远景，对话关闭丝滑还回自由视角。
    /// </summary>
    [DefaultExecutionOrder(975)]
    public sealed class DialogueCinematicCamera : MonoBehaviour
    {
        public static DialogueCinematicCamera Instance { get; private set; }
        public static bool IsControllingCamera => Instance != null && Instance.blend > 0.02f;

        Camera controlledCam;
        bool hasSavedFov;
        float savedFov = 60f;
        float blend;
        bool reverseShotToWukong;

        Vector3 currentCamPos;
        Quaternion currentCamRot = Quaternion.identity;
        bool camInitialized;

        Transform cachedPlayer;
        Transform cachedNpc;
        string cachedNpcId;

        Volume dofVolume;
        VolumeProfile dofProfile;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static DialogueCinematicCamera EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<DialogueCinematicCamera>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<DialogueCinematicCamera>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            SetupDofVolume();
        }

        void OnDisable()
        {
            RestoreCameraAndDof();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            RestoreCameraAndDof();
            if (dofProfile != null) Destroy(dofProfile);
        }

        void SetupDofVolume()
        {
            var go = new GameObject("DialogueCinematic_DOFVolume");
            go.transform.SetParent(transform, false);
            dofVolume = go.AddComponent<Volume>();
            dofVolume.isGlobal = true;
            dofVolume.priority = 110f;
            dofVolume.weight = 0f;

            dofProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var dof = dofProfile.Add<DepthOfField>(true);
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Gaussian;
            dof.gaussianStart.overrideState = true;
            dof.gaussianStart.value = 5.5f;
            dof.gaussianEnd.overrideState = true;
            dof.gaussianEnd.value = 26.0f;
            dof.gaussianMaxRadius.overrideState = true;
            dof.gaussianMaxRadius.value = 0.65f;
            dofVolume.profile = dofProfile;
        }

        void RestoreCameraAndDof()
        {
            if (hasSavedFov && controlledCam != null)
                controlledCam.fieldOfView = savedFov;
            hasSavedFov = false;
            controlledCam = null;
            blend = 0f;
            camInitialized = false;
            if (dofVolume != null) dofVolume.weight = 0f;
        }

        void LateUpdate()
        {
            bool wantControl = DialogueManager.IsOpen
                            && !MainMenu.IsOpen
                            && !NineHeavenCutscenePlayer.IsPlaying
                            && !StoryVideoPlayer.IsPlaying;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            blend = Mathf.MoveTowards(blend, wantControl ? 1f : 0f, dt * (wantControl ? 3.2f : 4.2f));
            if (dofVolume != null) dofVolume.weight = blend * 0.78f;

            if (blend <= 0.005f)
            {
                if (hasSavedFov) RestoreCameraAndDof();
                return;
            }

            var cam = controlledCam != null ? controlledCam : Camera.main;
            if (cam == null) return;
            controlledCam = cam;
            if (!hasSavedFov)
            {
                savedFov = cam.fieldOfView;
                hasSavedFov = true;
                currentCamPos = cam.transform.position;
                currentCamRot = cam.transform.rotation;
                camInitialized = true;
            }

            if (wantControl)
            {
                ResolveParticipants();
                DetermineShotSide();
            }

            if (cachedPlayer == null) return;

            Vector3 playerHead = cachedPlayer.position + Vector3.up * 1.52f;
            Vector3 npcHead = cachedNpc != null
                ? cachedNpc.position + Vector3.up * 1.56f
                : playerHead + cachedPlayer.forward * 2.6f;

            Vector3 axis = npcHead - playerHead;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.04f) axis = cachedPlayer.forward;
            axis.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, axis).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;

            Vector3 desiredPos;
            Vector3 lookTarget;
            if (reverseShotToWukong)
            {
                // 反打：越过 NPC 左肩望向悟空 3/4 正面
                desiredPos = npcHead + axis * 0.55f - right * 0.92f + Vector3.up * 0.14f;
                lookTarget = Vector3.Lerp(playerHead, npcHead, 0.18f);
            }
            else
            {
                // 正打：越过悟空右肩望向说话 NPC 3/4 正面
                desiredPos = playerHead - axis * 1.25f + right * 0.95f + Vector3.up * 0.16f;
                lookTarget = Vector3.Lerp(npcHead, playerHead, 0.20f);
            }

            // 墙壁/石柱防穿模 SphereCast 保护
            Vector3 castDir = desiredPos - lookTarget;
            float castDist = castDir.magnitude;
            if (castDist > 0.35f)
            {
                if (Physics.SphereCast(lookTarget, 0.22f, castDir / castDist, out RaycastHit hit, castDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && !IsActorCollider(hit.collider.transform))
                        desiredPos = lookTarget + (castDir / castDist) * Mathf.Max(0.85f, hit.distance - 0.18f);
                }
            }

            Quaternion desiredRot = Quaternion.LookRotation((lookTarget - desiredPos).normalized, Vector3.up);
            if (!camInitialized)
            {
                currentCamPos = desiredPos;
                currentCamRot = desiredRot;
                camInitialized = true;
            }
            else
            {
                float smooth = 1f - Mathf.Exp(-7.5f * dt);
                currentCamPos = Vector3.Lerp(currentCamPos, desiredPos, smooth);
                currentCamRot = Quaternion.Slerp(currentCamRot, desiredRot, smooth);
            }

            float ease = blend * blend * (3f - 2f * blend);
            cam.transform.position = Vector3.Lerp(cam.transform.position, currentCamPos, ease);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, currentCamRot, ease);
            cam.fieldOfView = Mathf.Lerp(savedFov, 40f, ease);
        }

        void ResolveParticipants()
        {
            if (cachedPlayer == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) cachedPlayer = tc.transform;
                else
                {
                    var go = GameObject.Find("Player");
                    if (go != null) cachedPlayer = go.transform;
                }
            }

            var dm = DialogueManager.Instance;
            string npcId = dm != null && dm.CurrentNpc != null ? dm.CurrentNpc.id : "";
            if (npcId == cachedNpcId && cachedNpc != null) return;

            cachedNpcId = npcId;
            cachedNpc = null;

            if (!string.IsNullOrEmpty(npcId))
            {
                var npcs = FindObjectsOfType<NpcInteractable>();
                for (int i = 0; i < npcs.Length; i++)
                {
                    if (npcs[i] != null && npcs[i].npcId == npcId)
                    {
                        cachedNpc = npcs[i].transform;
                        return;
                    }
                }
            }

            // 回退至锚点或最近 NPC
            if (dm != null && dm.CurrentNpc != null && !string.IsNullOrEmpty(dm.CurrentNpc.anchorId))
            {
                if (WorldAnchorRegistry.TryGet(dm.CurrentNpc.anchorId, out var anchor) && anchor != null)
                    cachedNpc = anchor.transform;
            }
        }

        void DetermineShotSide()
        {
            var dm = DialogueManager.Instance;
            var node = dm != null ? dm.CurrentNode : null;
            if (node == null) return;
            string sp = node.speaker ?? "";
            reverseShotToWukong = sp.Contains("悟空") || sp.Contains("大圣") || sp.Contains("石猴");
        }

        bool IsActorCollider(Transform t)
        {
            if (t == null) return false;
            if (cachedPlayer != null && (t == cachedPlayer || t.IsChildOf(cachedPlayer))) return true;
            if (cachedNpc != null && (t == cachedNpc || t.IsChildOf(cachedNpc))) return true;
            return false;
        }
    }
}
