using System;
using UnityEngine;

namespace Zaomeng.Player
{
    /// <summary>
    /// 《忆西游》悟空 V4 3A 主角无损场景热切换器（绝对不改动/删除老 33 骨基线资产！）：
    /// - 挂在 Player 根节点上，通过一键勾选 useWukongV4Hero 或菜单
    ///   「Tools -> Wukong V4 Candidate -> [一键启用/切回基线]」即时在九重天场景内无缝切换 V4 3A 黑金大圣与老基线；
    /// - 自动联动 WukongV4RuntimeAdapter / WukongFacialController / StaffFocusStanceSystem / TravelCombat。
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(10)]
    public sealed class WukongV4PlayerVisualSwapper : MonoBehaviour
    {
        public const string V4ChildName = "Wukong_V4_Hero_Candidate";

        [Header("无损一键切换（不破坏老 33 骨基线 MonkeyMesh / Wukong Native）")]
        public bool useWukongV4Hero = true;

        [Header("V4 3A 候选预制体引用（由一键菜单自动绑定）")]
        public GameObject v4HeroPrefab;

        [SerializeField] GameObject v4Instance;

        public GameObject ActiveV4Instance => v4Instance;

        int playGuardFrames;
        int lastChildCount = -1;

        void Awake()
        {
            // 关键 P0-2 修复：在 Order 10 抢先于 StaffVisual(20) / WukongNativeVisual(100) / WukongVolumeSkin(180)
            // 停用老 33 骨可视化脚本，彻底阻止 1,387,344 面 Preserve Volume Surface 生成与双猴重影套娃！
            if (Application.isPlaying && useWukongV4Hero)
            {
                SuppressLegacyComponentsImmediate();
            }
        }

        void OnEnable()
        {
            playGuardFrames = 0;
            lastChildCount = -1;
            ApplyVisualMode();
        }

        void Start()
        {
            ApplyVisualMode();
        }

        void LateUpdate()
        {
            if (!Application.isPlaying || !useWukongV4Hero || v4Instance == null || !v4Instance.activeInHierarchy)
                return;

            // 前 45 帧及后续每 30 帧（或子节点数变动时）持续巡检，防止任何延迟初始化的旧基线组件复活或生成 Preserve Volume Surface！
            playGuardFrames++;
            if (playGuardFrames <= 45 || (playGuardFrames % 30 == 0) || transform.childCount != lastChildCount)
            {
                lastChildCount = transform.childCount;
                ToggleBaselineVisuals(false);
            }
        }

        public void SetUseV4(bool enableV4)
        {
            useWukongV4Hero = enableV4;
            playGuardFrames = 0;
            lastChildCount = -1;
            ApplyVisualMode();
        }

        void SuppressLegacyComponentsImmediate()
        {
            var nativeVis = GetComponent<WukongNativeVisual>();
            if (nativeVis != null && nativeVis.enabled)
                nativeVis.enabled = false;
            var staffVis = GetComponent<StaffVisual>();
            if (staffVis != null && staffVis.enabled)
                staffVis.enabled = false;
            var mixamo = GetComponent<MixamoLocomotion>();
            if (mixamo != null && mixamo.enabled)
                mixamo.enabled = false;
            var legacyFacial = GetComponent<WukongFacialController>();
            if (legacyFacial != null && legacyFacial.enabled)
                legacyFacial.enabled = false;
            var poses = GetComponentsInChildren<WukongPose>(true);
            for (int i = 0; i < poses.Length; i++)
            {
                if (poses[i] != null && poses[i].enabled)
                    poses[i].enabled = false;
            }
            var volSkins = GetComponentsInChildren<WukongVolumeSkin>(true);
            for (int i = 0; i < volSkins.Length; i++)
            {
                if (volSkins[i] != null && volSkins[i].enabled)
                    volSkins[i].enabled = false;
            }
        }

        public void ApplyVisualMode()
        {
            // 查找已有 V4 子节点
            if (v4Instance == null)
            {
                Transform existing = transform.Find(V4ChildName);
                if (existing != null) v4Instance = existing.gameObject;
            }

            // 运行时若开启 V4 但未挂子节点，尝试自动实例化（仅在 PlayMode 执行，避免编辑态 [ExecuteAlways] 生成非预制体解包副本！）
            if (Application.isPlaying && useWukongV4Hero && v4Instance == null)
            {
                GameObject src = v4HeroPrefab != null
                    ? v4HeroPrefab
                    : Resources.Load<GameObject>(WukongV4RuntimeAdapter.CandidateResourcePathB);
                if (src != null)
                {
                    v4Instance = Instantiate(src, transform, false);
                    v4Instance.name = V4ChildName;
                    v4Instance.transform.localPosition = Vector3.zero;
                    v4Instance.transform.localRotation = Quaternion.identity;
                    v4Instance.transform.localScale = Vector3.one;
                }
            }

            bool v4Ready = useWukongV4Hero && v4Instance != null;
            if (v4Instance != null)
            {
                v4Instance.SetActive(v4Ready);
                if (v4Ready)
                    AlignV4FeetToPlayerCapsule(v4Instance.transform);
            }

            // 仅在内存中切换显隐老 33 骨视觉子节点（无论嵌套几层都彻底隐藏旧模型 Mesh 与 WukongVolumeSkin，绝不破坏任何磁盘文件！）
            ToggleBaselineVisuals(!v4Ready);

            // 通知同级 WukongV4RuntimeAdapter（保持双组件状态 100% 同步；V4 启用时由 WukongV4RuntimeAdapter 独权驱动面部与眼睫毛，不再挂载老 WukongFacialController 避免抢权！）
            var adapter = GetComponent<WukongV4RuntimeAdapter>();
            if (adapter != null)
                adapter.SyncFromVisualSwapper(v4Ready, v4Instance);
        }

        void AlignV4FeetToPlayerCapsule(Transform v4Tr)
        {
            // 自动对齐 Player 根节点胶囊底面，确保 V4 大圣双靴严丝合缝贴地（0 悬浮！）
            float footLocalY = 0f;
            var cc = GetComponent<CharacterController>();
            if (cc != null)
            {
                footLocalY = cc.center.y - Mathf.Max(cc.height * 0.5f, cc.radius);
            }
            else
            {
                var cap = GetComponent<CapsuleCollider>();
                if (cap != null)
                    footLocalY = cap.center.y - Mathf.Max(cap.height * 0.5f, cap.radius);
            }
            if (footLocalY < -0.05f && footLocalY > -1.5f)
                v4Tr.localPosition = new Vector3(0f, footLocalY, 0f);
            else
                v4Tr.localPosition = Vector3.zero;
        }

        public void ToggleBaselineVisuals(bool visible)
        {
            // 1. 启停老 33 骨 WukongNativeVisual / StaffVisual / MixamoLocomotion / WukongPose / WukongFacialController（切回基线时 100% 无损恢复！）
            var nativeVis = GetComponent<WukongNativeVisual>();
            if (nativeVis != null && nativeVis.enabled != visible)
                nativeVis.enabled = visible;

            var staffVis = GetComponent<StaffVisual>();
            if (staffVis != null && staffVis.enabled != visible)
                staffVis.enabled = visible;

            var mixamo = GetComponent<MixamoLocomotion>();
            if (mixamo != null && mixamo.enabled != visible)
                mixamo.enabled = visible;

            var legacyFacial = GetComponent<WukongFacialController>();
            if (legacyFacial != null && legacyFacial.enabled != visible)
                legacyFacial.enabled = visible;

            var poses = GetComponentsInChildren<WukongPose>(true);
            for (int i = 0; i < poses.Length; i++)
            {
                if (poses[i] != null && poses[i].enabled != visible)
                    poses[i].enabled = visible;
            }

            // 2. 彻底停用/恢复任意嵌套深度的 WukongVolumeSkin（1,387,344 面 ComputeShader 蒙皮）
            var volSkins = GetComponentsInChildren<WukongVolumeSkin>(true);
            for (int i = 0; i < volSkins.Length; i++)
            {
                var vs = volSkins[i];
                if (vs == null) continue;
                if (v4Instance != null && vs.transform.IsChildOf(v4Instance.transform)) continue;
                if (vs.enabled != visible) vs.enabled = visible;
            }

            // 3. 显隐任意嵌套深度的 Wukong Native / Wukong Native Attack / Preserve Volume Surface 节点
            var allTransforms = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || tr == transform) continue;
                if (v4Instance != null && tr.IsChildOf(v4Instance.transform)) continue;
                string n = tr.name;
                if (n == "Preserve Volume Surface" || n == "Wukong Native" || n == "Wukong Native Attack")
                {
                    if (!visible && tr.gameObject.activeSelf)
                        tr.gameObject.SetActive(false);
                    else if (visible && n != "Wukong Native Attack" && !tr.gameObject.activeSelf)
                        tr.gameObject.SetActive(true);
                }
            }

            // 4. 遍历 Player 下全部非 V4、非特效的 MeshRenderer / SkinnedMeshRenderer（彻底隐藏嵌套任意深度的 MonkeyMesh / Wukong Native / Preserve Volume Surface / 旧 StaffVisual！）
            var allRenderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null) continue;
                if (v4Instance != null && r.transform.IsChildOf(v4Instance.transform)) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                // The mounted nimbus owns mesh puffs as well as particles. Never classify its deck as a legacy body.
                if (r.GetComponentInParent<Zaomeng.Systems.VFX3A.Vfx3ACloudNimbusRig>(true) != null) continue;
                if (!visible)
                {
                    r.enabled = false;
                    r.forceRenderingOff = true;
                }
                else
                {
                    // 若该节点挂有已启用的 WukongVolumeSkin，则尊重其隐藏原 SkinnedMesh 的逻辑，仅恢复 Surface
                    bool ownedByActiveVolumeSkin = r.GetComponent<WukongVolumeSkin>() != null && r.GetComponent<WukongVolumeSkin>().enabled;
                    r.enabled = true;
                    r.forceRenderingOff = ownedByActiveVolumeSkin;
                }
            }
        }
    }
}
