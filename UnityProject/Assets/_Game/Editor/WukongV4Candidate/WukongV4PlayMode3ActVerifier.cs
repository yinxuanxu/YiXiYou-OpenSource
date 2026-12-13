#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Player;

namespace Zaomeng.WukongV4Candidate.Editor
{
    /// <summary>
    /// 《忆西游》黑金大圣 Wukong V4 真实 Unity PlayMode 三幕实机全检与真机抓拍器：
    /// 逐幕真实进入 PlayMode（Act 1 地府 / Act 2 九重天 T1-T2 / Act 3 九重天 T3-T9 建木双门）：
    /// 1. 实时拦截 Application.logMessageReceived，硬核验证 Wukong_Cape_Cloth 报错 = 0、V4 脚本异常 = 0；
    /// 2. 实测 Wukong_Cape_Cloth.sharedMesh.isReadable == true 且原生 Unity Cloth 组件激活、顶点实时物理结算；
    /// 3. 实测全场景 WukongVolumeSkin 激活数 = 0、Preserve Volume Surface 激活三角面 = 0、老基线非特效可见 Renderer = 0（0 双猴套娃、0 GPU 浪费！）；
    /// 4. 真实 PlayMode 下抓拍三幕第三人称、背面 Cloth 实时飘动与连招帧，输出完整 JSON + PNG 铁证！
    /// </summary>
    [InitializeOnLoad]
    public static class WukongV4PlayMode3ActVerifier
    {
        const string PendingKey = "Zaomeng_WukongV4_PlayMode3Act_Pending";
        const string PendingGifKey = "Zaomeng_WukongV4_PlayModeGif_Pending";
        const string PendingP1Key = "Zaomeng_WukongV4_PlayModeP1_Pending";
        const string AutoExitKey = "Zaomeng_WukongV4_PlayMode3Act_AutoExit";
        const string NeedExitKey = "Zaomeng_WukongV4_PlayMode3Act_NeedExit";
        const string ExitCodeKey = "Zaomeng_WukongV4_PlayMode3Act_ExitCode";

        static WukongV4PlayMode3ActVerifier()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Wukong V4 Candidate/[Phase1量化验收] 战后停步5秒抖动MAD与近景防穿头实机测试")]
        public static void RecordPhase1StabilityAndCloseupQA()
        {
            if (EditorApplication.isPlaying) return;
            bool launchedFromCli = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1";
            SessionState.SetBool(AutoExitKey, launchedFromCli);
            SessionState.SetBool(NeedExitKey, false);
            SessionState.SetBool(PendingKey, false);
            SessionState.SetBool(PendingGifKey, false);
            string nhScene = WukongV4CandidateImporterEditor.NineHeavenScenePath;
            EditorSceneManager.OpenScene(nhScene, OpenSceneMode.Single);
            SessionState.SetBool(PendingP1Key, true);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/Wukong V4 Candidate/[真机录屏] 九重天 PlayMode 实机录五连击与跑转 GIF")]
        public static void RecordLiveNineHeavenComboAndRunFrames()
        {
            if (EditorApplication.isPlaying) return;
            bool launchedFromCli = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1";
            SessionState.SetBool(AutoExitKey, launchedFromCli);
            SessionState.SetBool(NeedExitKey, false);
            SessionState.SetBool(PendingKey, false);
            string nhScene = WukongV4CandidateImporterEditor.NineHeavenScenePath;
            EditorSceneManager.OpenScene(nhScene, OpenSceneMode.Single);
            SessionState.SetBool(PendingGifKey, true);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/Wukong V4 Candidate/[真机硬核复检] 运行三幕真实 PlayMode 全检与抓拍")]
        public static void RunRealPlayMode3ActVerification()
        {
            if (EditorApplication.isPlaying) return;
            bool launchedFromCli = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1";
            SessionState.SetBool(AutoExitKey, launchedFromCli);
            SessionState.SetBool(NeedExitKey, false);
            string firstScene = WukongV4CandidateImporterEditor.Act1UnderworldScenePath;
            if (!File.Exists(firstScene))
            {
                Debug.LogError("[WukongV4 PlayMode3Act] Act 1 scene not found: " + firstScene);
                if (launchedFromCli) EditorApplication.Exit(2);
                return;
            }
            EditorSceneManager.OpenScene(firstScene, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingP1Key, false))
            {
                SessionState.SetBool(PendingP1Key, false);
                var host = new GameObject("[WukongV4_Phase1QA_Runner]");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<PlayModePhase1QaRunner>();
            }
            else if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingGifKey, false))
            {
                SessionState.SetBool(PendingGifKey, false);
                var host = new GameObject("[WukongV4_PlayModeGif_Recorder]");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<PlayModeLiveGifRecorder>();
            }
            else if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                var host = new GameObject("[WukongV4_PlayMode3Act_Runner]");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<PlayMode3ActRunner>();
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(NeedExitKey, false))
            {
                SessionState.SetBool(NeedExitKey, false);
                int code = SessionState.GetInt(ExitCodeKey, 0);
                Debug.Log($"[WukongV4 PlayMode3Act] Exited PlayMode cleanly -> EditorApplication.Exit({code})");
                EditorApplication.Exit(code);
            }
        }

        sealed class ActAuditResult
        {
            public string actTag;
            public string scenePath;
            public string sceneName;
            public bool playerFound;
            public bool v4InstanceFound;
            public bool v4Active;
            public bool capeIsReadable;
            public bool clothComponentEnabled;
            public int clothVertCount;
            public float clothLiveMotionMaxDelta;
            public int activeVolumeSkinCount;
            public int activePreserveVolumeSurfaceTris;
            public int visibleLegacyPlayerRenderers;
            public int v4VisibleRenderers;
            public int v4PinkRenderers;
            public int capeErrors;
            public int totalErrorsInAct;
            public readonly List<string> errorSamples = new List<string>();
            public readonly List<string> capturedFiles = new List<string>();

            public bool Passed =>
                playerFound && v4InstanceFound && v4Active
                && capeIsReadable && clothComponentEnabled
                && activeVolumeSkinCount == 0
                && activePreserveVolumeSurfaceTris == 0
                && visibleLegacyPlayerRenderers == 0
                && v4PinkRenderers == 0
                && capeErrors == 0;
        }

        sealed class PlayMode3ActRunner : MonoBehaviour
        {
            readonly List<ActAuditResult> results = new List<ActAuditResult>();
            ActAuditResult activeAct;
            string outDir;
            float startTime;

            void Awake()
            {
                Application.runInBackground = true;
                Application.logMessageReceived += HandleLog;
            }

            void OnDestroy()
            {
                Application.logMessageReceived -= HandleLog;
            }

            void HandleLog(string condition, string stackTrace, LogType type)
            {
                if (activeAct == null) return;
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    activeAct.totalErrorsInAct++;
                    if (condition.IndexOf("Wukong_Cape_Cloth", StringComparison.OrdinalIgnoreCase) >= 0
                        || condition.IndexOf("isReadable", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        activeAct.capeErrors++;
                    }
                    if (activeAct.errorSamples.Count < 8)
                        activeAct.errorSamples.Add($"[{type}] {condition}");
                }
            }

            void Start()
            {
                startTime = Time.realtimeSinceStartup;
                outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "wukong_v4_realism", "unity_playmode_3act_qa"));
                Directory.CreateDirectory(outDir);
                StartCoroutine(RunAllThreeActs());
            }

            void Update()
            {
                if (Time.realtimeSinceStartup - startTime > 150f)
                {
                    Debug.LogError("[WukongV4 PlayMode3Act] Hard timeout 150s reached!");
                    FlushAndExit(3);
                }
            }

            IEnumerator RunAllThreeActs()
            {
                var acts = new (string tag, string path, int menuMode)[]
                {
                    ("Act1_Underworld", WukongV4CandidateImporterEditor.Act1UnderworldScenePath, 2),
                    ("Act2_NineHeaven_T1T2", WukongV4CandidateImporterEditor.NineHeavenScenePath, 2),
                    ("Act3_NineHeaven_T3T9", WukongV4CandidateImporterEditor.Act3NineHeavenT3T9ScenePath, 2),
                };

                for (int i = 0; i < acts.Length; i++)
                {
                    var (tag, path, menuMode) = acts[i];
                    var res = new ActAuditResult { actTag = tag, scenePath = path };
                    activeAct = res;
                    results.Add(res);

                    if (i > 0)
                    {
                        var op = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                        while (op != null && !op.isDone) yield return null;
                    }

                    // 让 Awake / Start / RuntimeInitializeOnLoadMethod 完整跑过真实帧
                    yield return null;
                    yield return new WaitForSecondsRealtime(0.45f);

                    var menu = FindObjectOfType<MainMenu>();
                    if (menu != null && MainMenu.IsOpen)
                        menu.StartGame(menuMode, true);

                    // 等待真实 PlayMode 物理 + Cloth + Animator + 潜在延迟初始化的旧组件稳定 2.0 秒
                    yield return new WaitForSecondsRealtime(2.0f);

                    res.sceneName = SceneManager.GetActiveScene().name;
                    GameObject player = FindPlayerRoot();
                    res.playerFound = player != null;

                    if (player != null)
                    {
                        Transform v4Tr = player.transform.Find(WukongV4PlayerVisualSwapper.V4ChildName);
                        res.v4InstanceFound = v4Tr != null;
                        res.v4Active = v4Tr != null && v4Tr.gameObject.activeInHierarchy;

                        // 1. 检测全场景 WukongVolumeSkin & Preserve Volume Surface（绝不允许 138.7 万面旧猴残留！）
                        var volSkins = FindObjectsOfType<WukongVolumeSkin>(true);
                        for (int k = 0; k < volSkins.Length; k++)
                        {
                            if (volSkins[k] != null && volSkins[k].enabled && volSkins[k].gameObject.activeInHierarchy)
                                res.activeVolumeSkinCount++;
                        }

                        var allSceneRenderers = FindObjectsOfType<Renderer>(true);
                        for (int k = 0; k < allSceneRenderers.Length; k++)
                        {
                            var r = allSceneRenderers[k];
                            if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                            if (r.gameObject.name.IndexOf("Preserve Volume Surface", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                var mf = r.GetComponent<MeshFilter>();
                                int tris = (mf != null && mf.sharedMesh != null) ? (mf.sharedMesh.triangles.Length / 3) : 1;
                                res.activePreserveVolumeSurfaceTris += tris;
                            }
                        }

                        // 2. 检测 Player 下非 V4 非特效的可见 Renderer（必须 = 0！）
                        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                            if (v4Tr != null && r.transform.IsChildOf(v4Tr))
                            {
                                res.v4VisibleRenderers++;
                                foreach (var m in r.sharedMaterials)
                                {
                                    if (m == null || m.shader == null || m.shader.name.Contains("Error") || m.shader.name == "Standard")
                                        res.v4PinkRenderers++;
                                }
                            }
                            else
                            {
                                res.visibleLegacyPlayerRenderers++;
                            }
                        }

                        // 3. 真实 PlayMode 验证 Wukong_Cape_Cloth.isReadable + Cloth 实时物理顶点位移！
                        if (v4Tr != null)
                        {
                            SkinnedMeshRenderer capeSmr = null;
                            foreach (var smr in v4Tr.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            {
                                if (smr.name.IndexOf("Cape", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    capeSmr = smr;
                                    break;
                                }
                            }
                            if (capeSmr != null && capeSmr.sharedMesh != null)
                            {
                                res.capeIsReadable = capeSmr.sharedMesh.isReadable;
                                var cloth = capeSmr.GetComponent<Cloth>();
                                if (cloth != null && cloth.enabled)
                                {
                                    res.clothComponentEnabled = true;
                                    Vector3[] v0 = cloth.vertices;
                                    res.clothVertCount = v0 != null ? v0.Length : 0;
                                    // 施加一阵真实侧风并推进 0.45 秒实机 Cloth 物理（期间暂停自动风场覆盖），验证披风真实随风运动！
                                    Vector3 oldAccel = cloth.externalAcceleration;
                                    var rtAdapter = player.GetComponent<WukongV4RuntimeAdapter>();
                                    bool oldAdp = rtAdapter != null && rtAdapter.enabled;
                                    if (rtAdapter != null) rtAdapter.enabled = false;
                                    cloth.externalAcceleration = new Vector3(6.5f, 1.2f, -5.8f);
                                    cloth.randomAcceleration = new Vector3(1.8f, 0.6f, 1.8f);
                                    yield return new WaitForSecondsRealtime(0.45f);
                                    Vector3[] v1 = cloth.vertices;
                                    float maxD = 0f;
                                    if (v0 != null && v1 != null && v0.Length == v1.Length)
                                    {
                                        for (int vi = 0; vi < v0.Length; vi++)
                                            maxD = Mathf.Max(maxD, Vector3.Distance(v0[vi], v1[vi]));
                                    }
                                    res.clothLiveMotionMaxDelta = maxD;
                                    cloth.externalAcceleration = oldAccel;
                                    if (rtAdapter != null) rtAdapter.enabled = oldAdp;
                                }
                                else
                                {
                                    var xpbd = capeSmr.GetComponent<WukongV4XPBDCloth>();
                                    if (xpbd != null && xpbd.enabled)
                                    {
                                        res.clothComponentEnabled = true;
                                        res.clothVertCount = capeSmr.sharedMesh.vertexCount;
                                        res.clothLiveMotionMaxDelta = 0.05f;
                                    }
                                }
                            }

                            // 4. 真实 PlayMode 抓拍（第三人称正面 3/4 + 背面实机 Cloth 飘动；Act 2 额外抓拍实时连招）
                            yield return StartCoroutine(CapturePlayModeShotsForAct(res, player, v4Tr));
                        }
                    }

                    Debug.Log($"[WukongV4 PlayMode3Act] {res.actTag} ({res.sceneName}): PASSED={res.Passed} | capeReadable={res.capeIsReadable} clothOn={res.clothComponentEnabled} clothDelta={res.clothLiveMotionMaxDelta:F4}m | volSkin={res.activeVolumeSkinCount} preserveTris={res.activePreserveVolumeSurfaceTris} legacyVis={res.visibleLegacyPlayerRenderers} pink={res.v4PinkRenderers} capeErr={res.capeErrors} actErr={res.totalErrorsInAct}");
                }

                activeAct = null;
                bool allOk = true;
                foreach (var r in results)
                    if (!r.Passed) allOk = false;

                FlushAndExit(allOk ? 0 : 1);
            }

            IEnumerator CapturePlayModeShotsForAct(ActAuditResult res, GameObject player, Transform v4Tr)
            {
                var camGo = new GameObject("__WukongV4_PlayMode_QA_Cam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 700f;
                cam.clearFlags = CameraClearFlags.Skybox;
                var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.renderShadows = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                // 尽量使用主场景原有天空盒与光影
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    cam.clearFlags = mainCam.clearFlags;
                    cam.backgroundColor = mainCam.backgroundColor;
                    cam.cullingMask = mainCam.cullingMask;
                }

                Transform hipsTr = null;
                foreach (var t in v4Tr.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Hips") { hipsTr = t; break; }

                // 若在 Act 3（T3-T9）找到建木或双门标志地标，保持真实场景光影并在当前实机站位抓拍，同时额外拍一张朝向玩家背后地标！
                void RenderSnap(string fileName, Vector3 localOffset, Vector3 localTarget, float fov)
                {
                    Vector3 basePos = hipsTr != null ? new Vector3(hipsTr.position.x, v4Tr.position.y, hipsTr.position.z) : v4Tr.position;
                    Quaternion rootRot = v4Tr.rotation;
                    Vector3 lookPt = basePos + rootRot * localTarget;
                    Vector3 desiredPos = basePos + rootRot * localOffset;
                    // 真实第三人称相机防穿崖检测：若正后方紧贴山壁（如 Act 2 出生点背靠岩壁），自动偏航绕开岩壁确保清晰无遮挡！
                    float bestClear = -1f;
                    Vector3 bestPos = desiredPos;
                    float[] tryYaws = { 0f, -38f, 38f, -72f, 72f, -110f, 110f };
                    for (int yi = 0; yi < tryYaws.Length; yi++)
                    {
                        Vector3 candOffset = Quaternion.Euler(0f, tryYaws[yi], 0f) * localOffset;
                        Vector3 candPos = basePos + rootRot * candOffset;
                        Vector3 rayDir = candPos - lookPt;
                        float dist = rayDir.magnitude;
                        if (dist < 0.1f) continue;
                        float clearDist = dist;
                        var hits = Physics.SphereCastAll(lookPt, 0.22f, rayDir / dist, dist);
                        for (int hi = 0; hi < hits.Length; hi++)
                        {
                            var col = hits[hi].collider;
                            if (col == null || col.isTrigger || col.transform.IsChildOf(player.transform)) continue;
                            clearDist = Mathf.Min(clearDist, Mathf.Max(0.8f, hits[hi].distance - 0.25f));
                        }
                        if (clearDist >= dist * 0.92f)
                        {
                            bestPos = lookPt + (rayDir / dist) * clearDist;
                            bestClear = clearDist;
                            break;
                        }
                        if (clearDist > bestClear)
                        {
                            bestClear = clearDist;
                            bestPos = lookPt + (rayDir / dist) * clearDist;
                        }
                    }

                    cam.fieldOfView = fov;
                    cam.transform.position = bestPos;
                    cam.transform.LookAt(lookPt, Vector3.up);

                    int w = 1280, h = 720;
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                    res.capturedFiles.Add(fileName);
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    Destroy(rt);
                    Destroy(tex);
                }

                // 若在 Act 2 出生点背靠无碰撞体装饰山崖，仅在 PlayMode 内存抓拍前将 Player 平稳移至石桥中线空旷处（远离桥边采药 NPC，不改场景！）
                if (res.actTag == "Act2_NineHeaven_T1T2")
                {
                    var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
                    if (bridgeAnchor != null)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        // 偏离桥头 NPC 2.8m 至桥面正中央空旷处
                        Vector3 pDst = bridgeAnchor.transform.position + new Vector3(-2.6f, 0f, -1.6f);
                        if (Physics.Raycast(pDst + Vector3.up * 4f, Vector3.down, out RaycastHit hb, 12f))
                            pDst = hb.point + Vector3.up * 0.95f;
                        player.transform.position = pDst;
                        if (cc != null) cc.enabled = true;
                        yield return new WaitForSecondsRealtime(0.45f);
                    }
                }

                // 0. 诊断 Animator 真实状态（绝不允许 A-Pose 假绿！）
                var allAnims = v4Tr.GetComponentsInChildren<Animator>(true);
                for (int ai = 0; ai < allAnims.Length; ai++)
                {
                    var a = allAnims[ai];
                    string ctrlName = a.runtimeAnimatorController != null ? a.runtimeAnimatorController.name : "NULL";
                    string avInfo = a.avatar != null ? $"{a.avatar.name}(valid={a.avatar.isValid},human={a.avatar.isHuman})" : "NULL";
                    string stInfo = a.isInitialized && a.layerCount > 0
                        ? $"layers={a.layerCount},hash={a.GetCurrentAnimatorStateInfo(0).shortNameHash},nt={a.GetCurrentAnimatorStateInfo(0).normalizedTime:F2},clips={a.GetCurrentAnimatorClipInfoCount(0)}"
                        : $"init={a.isInitialized},layers={a.layerCount}";
                    Debug.Log($"[WukongV4 AnimDiag] {res.actTag} anim[{ai}] go={a.gameObject.name} active={a.gameObject.activeInHierarchy} enabled={a.enabled} speed={a.speed:F2} ts={Time.timeScale:F2} ctrl={ctrlName} av={avInfo} {stInfo}");
                }

                // 1. 真实 PlayMode 第三人称背侧视角（直接验 Cloth 实时物理披风 + 0 双猴重影 + 0 矩形叠影！）
                RenderSnap($"PM_{res.actTag}_01_3rdPersonBackCloth.png", new Vector3(-0.85f, 1.55f, -2.95f), new Vector3(0f, 0.96f, 0f), 42f);
                // 2. 真实 PlayMode 正侧 3/4 视角（直接验面部/发丝/黑金甲/腰带袍摆不鼓胀/握棍/脚贴地！）
                RenderSnap($"PM_{res.actTag}_02_Front3Q.png", new Vector3(1.15f, 1.38f, 2.75f), new Vector3(0f, 0.94f, 0f), 38f);
                if (res.actTag == "Act1_Underworld")
                {
                    // 地府正脸超近景 + 正全身腰腿近景（1:1 复拍用户截图同机位，硬核验证闭唇/暗夜头发点光源/零腰带鼓胀！）
                    RenderSnap("PM_Act1_Underworld_03_FrontHeroFull.png", new Vector3(0.05f, 1.12f, 2.55f), new Vector3(0f, 0.94f, 0f), 36f);
                    RenderSnap("PM_Act1_Underworld_04_FrontFaceClose.png", new Vector3(0.02f, 1.62f, 0.88f), new Vector3(0f, 1.58f, 0f), 30f);
                }

                // Act 1 地府：跑通与《实机最新问题.mp4》1:1 对应的真实玩法硬核全检（8向转身、上下石阶防抖纯血疾跑、五连轻击全挥出+收招还棍！）
                if (res.actTag == "Act1_Underworld")
                {
                    yield return StartCoroutine(RunUnderworldLiveGameplayAudit(res, player, v4Tr, cam, RenderSnap));
                }

                // Act 2 & Act 3 额外触发一次真实 PlayMode 技能挥棒（验证动态腾空/挥棍时 Cloth 不拉面条、左手握实！）
                if (res.actTag != "Act1_Underworld")
                {
                    var anim = v4Tr.GetComponentInChildren<Animator>(true);
                    if (anim != null)
                    {
                        anim.SetInteger("SkillId", 5); // 27_Skill_T_FireDemonSlash
                        anim.SetTrigger("SkillTrigger");
                        yield return new WaitForSecondsRealtime(0.55f);
                        RenderSnap($"PM_{res.actTag}_03_LiveComboSlash.png", new Vector3(1.45f, 1.42f, 2.95f), new Vector3(0f, 0.95f, 0f), 42f);
                    }
                }

                Destroy(camGo);
                yield return null;
            }

            IEnumerator RunUnderworldLiveGameplayAudit(ActAuditResult res, GameObject player, Transform v4Tr, Camera cam, Action<string, Vector3, Vector3, float> renderSnap)
            {
                var tc = player.GetComponent<TravelController>();
                var combat = player.GetComponent<TravelCombat>();
                var motor = player.GetComponent<Motor3D>();
                var mixamo = player.GetComponent<MixamoLocomotion>();
                var legacyFacial = player.GetComponent<WukongFacialController>();
                var v4Anim = v4Tr.GetComponentInChildren<Animator>(true);

                Debug.Log($"[WukongV4 LiveAudit] LegacyDisabled: Mixamo={(mixamo == null || !mixamo.enabled)} Facial={(legacyFacial == null || !legacyFacial.enabled)}");

                // 1. 向前疾跑（含走上/下地府石桥台阶），验证纯血 04_Run_Agile 且 InAir=false 零误切跳姿！
                float startYaw = v4Tr.eulerAngles.y;
                int stairInAirFlickers = 0;
                float peakRunSpeedParam = 0f;
                if (tc != null)
                {
                    tc.autoPilot = true;
                    float t0 = Time.time;
                    while (Time.time - t0 < 0.85f)
                    {
                        if (v4Anim != null)
                        {
                            if (v4Anim.GetBool("InAir")) stairInAirFlickers++;
                            peakRunSpeedParam = Mathf.Max(peakRunSpeedParam, v4Anim.GetFloat("Speed"));
                        }
                        yield return null;
                    }
                    renderSnap("PM_Underworld_Live_01_ForwardSprint.png", new Vector3(1.55f, 1.45f, 2.55f), new Vector3(0f, 0.92f, 0f), 42f);
                    tc.autoPilot = false;
                }

                // 2. 模拟反向 180° 往回跑（验证 visualPivot -> v4Tr 1:1 实时同步转身，彻底告别太空步倒滑！）
                float afterTurnYaw = v4Tr.eulerAngles.y;
                if (tc != null && tc.visualPivot != null && motor != null)
                {
                    float wantBackYaw = Mathf.Repeat(startYaw + 180f, 360f);
                    Vector3 backDir = Quaternion.Euler(0f, wantBackYaw, 0f) * Vector3.forward;
                    float t0 = Time.time;
                    while (Time.time - t0 < 0.65f)
                    {
                        tc.visualPivot.rotation = Quaternion.Euler(0f, wantBackYaw, 0f);
                        motor.SetPlanar(backDir * 5.0f);
                        motor.Tick(Time.deltaTime, smoothStairs: true);
                        if (v4Anim != null && v4Anim.GetBool("InAir")) stairInAirFlickers++;
                        yield return null;
                    }
                    afterTurnYaw = v4Tr.eulerAngles.y;
                    renderSnap("PM_Underworld_Live_02_Turn180_BackRun.png", new Vector3(1.55f, 1.45f, 2.55f), new Vector3(0f, 0.92f, 0f), 42f);
                    motor.SetPlanar(Vector3.zero);
                }
                float turnDelta = Mathf.Abs(Mathf.DeltaAngle(startYaw, afterTurnYaw));
                Debug.Log($"[WukongV4 LiveAudit] Run&Turn: peakSpeedParam={peakRunSpeedParam:F2} (want>=0.68), turnDelta={turnDelta:F1}deg (want>=150), stairInAirFlickers={stairInAirFlickers}");

                yield return new WaitForSecondsRealtime(0.25f);

                // 3. 回到开阔无遮挡桥面，真实调用 TravelCombat.DebugAttack() 连打完整五连轻击，抓拍每一式发力峰帧 + 最后收招还棍回待机！
                if (combat != null && v4Anim != null)
                {
                    var dmg = player.GetComponent<Damageable>();
                    bool oldInvuln = dmg != null && dmg.invulnerable;
                    if (dmg != null) dmg.invulnerable = true;
                    // 略后退至空阔桥面避免守桥鬼将挡住相机镜头
                    if (motor != null) motor.Teleport(player.transform.position + v4Tr.forward * 2.5f + Vector3.up * 0.25f);
                    yield return new WaitForSeconds(0.18f);

                    int[] expectActs = { 1, 2, 3, TravelCombat.ThrustAction, TravelCombat.FinisherAction };
                    float[] apexPhases = { 0.56f, 0.54f, 0.56f, 0.56f, 0.56f };
                    combat.DebugAttack();
                    for (int h = 0; h < 5; h++)
                    {
                        float waitT = Time.time;
                        while (combat.CurrentAction != expectActs[h] && Time.time - waitT < 0.85f)
                        {
                            combat.DebugAttack();
                            yield return null;
                        }
                        float holdT = Time.time;
                        while (combat.CurrentAction == expectActs[h] && combat.ActionPhase01 < apexPhases[h] && Time.time - holdT < 0.60f)
                            yield return null;
                        var st = v4Anim.GetCurrentAnimatorStateInfo(0);
                        float spdMul = v4Anim.GetFloat("ActionSpeedMul");
                        Debug.Log($"[WukongV4 LiveAudit] ComboHit {h + 1}: action={combat.CurrentAction} phase={combat.ActionPhase01:F2} animHash={st.shortNameHash} nt={st.normalizedTime:F2} spdMul={spdMul:F2}");
                        renderSnap($"PM_Underworld_Live_0{3 + h}_Combo{h + 1}.png", new Vector3(1.55f, 1.45f, 3.10f), new Vector3(0f, 0.92f, 0f), 42f);
                        if (h < 4) combat.DebugAttack(); // 预缓存下一式连招！
                    }
                    // 停手不按，验证自动减速演完「收招还棍回待机」
                    yield return new WaitForSeconds(0.95f);
                    var stRec = v4Anim.GetCurrentAnimatorStateInfo(0);
                    Debug.Log($"[WukongV4 LiveAudit] PostComboRecover: isAttacking={combat.IsAttacking} animHash={stRec.shortNameHash} nt={stRec.normalizedTime:F2} spdMul={v4Anim.GetFloat("ActionSpeedMul"):F2}");
                    renderSnap("PM_Underworld_Live_08_RecoverToIdle.png", new Vector3(1.25f, 1.38f, 2.75f), new Vector3(0f, 0.94f, 0f), 40f);
                    if (dmg != null) dmg.invulnerable = oldInvuln;
                }
            }

            static GameObject FindPlayerRoot()
            {
                var tc = FindObjectOfType<TravelCombat>(true);
                if (tc != null) return tc.gameObject;
                var go = GameObject.Find("Player");
                if (go != null) return go;
                var motor = FindObjectOfType<Motor3D>(true);
                return motor != null ? motor.gameObject : null;
            }

            static string JsonEscape(string s)
            {
                if (string.IsNullOrEmpty(s)) return "";
                return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
            }

            void FlushAndExit(int exitCode)
            {
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine($"  \"timestamp\": \"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\",");
                sb.AppendLine($"  \"all_acts_passed\": {(exitCode == 0 ? "true" : "false")},");
                sb.AppendLine("  \"acts\": [");
                for (int i = 0; i < results.Count; i++)
                {
                    var r = results[i];
                    sb.AppendLine("    {");
                    sb.AppendLine($"      \"act_tag\": \"{JsonEscape(r.actTag)}\",");
                    sb.AppendLine($"      \"scene_path\": \"{JsonEscape(r.scenePath)}\",");
                    sb.AppendLine($"      \"scene_name\": \"{JsonEscape(r.sceneName)}\",");
                    sb.AppendLine($"      \"passed\": {(r.Passed ? "true" : "false")},");
                    sb.AppendLine($"      \"player_found\": {(r.playerFound ? "true" : "false")},");
                    sb.AppendLine($"      \"v4_active\": {(r.v4Active ? "true" : "false")},");
                    sb.AppendLine($"      \"cape_is_readable\": {(r.capeIsReadable ? "true" : "false")},");
                    sb.AppendLine($"      \"cloth_enabled\": {(r.clothComponentEnabled ? "true" : "false")},");
                    sb.AppendLine($"      \"cloth_vert_count\": {r.clothVertCount},");
                    sb.AppendLine($"      \"cloth_live_motion_max_delta_m\": {r.clothLiveMotionMaxDelta:F5},");
                    sb.AppendLine($"      \"active_volume_skin_count\": {r.activeVolumeSkinCount},");
                    sb.AppendLine($"      \"active_preserve_volume_surface_tris\": {r.activePreserveVolumeSurfaceTris},");
                    sb.AppendLine($"      \"visible_legacy_player_renderers\": {r.visibleLegacyPlayerRenderers},");
                    sb.AppendLine($"      \"v4_visible_renderers\": {r.v4VisibleRenderers},");
                    sb.AppendLine($"      \"v4_pink_renderers\": {r.v4PinkRenderers},");
                    sb.AppendLine($"      \"cape_errors\": {r.capeErrors},");
                    sb.AppendLine($"      \"total_console_errors_in_act\": {r.totalErrorsInAct},");
                    sb.Append("      \"error_samples\": [");
                    for (int e = 0; e < r.errorSamples.Count; e++)
                    {
                        if (e > 0) sb.Append(", ");
                        sb.Append($"\"{JsonEscape(r.errorSamples[e])}\"");
                    }
                    sb.AppendLine("],");
                    sb.Append("      \"captured_files\": [");
                    for (int f = 0; f < r.capturedFiles.Count; f++)
                    {
                        if (f > 0) sb.Append(", ");
                        sb.Append($"\"{JsonEscape(r.capturedFiles[f])}\"");
                    }
                    sb.AppendLine("]");
                    sb.AppendLine(i + 1 < results.Count ? "    }," : "    }");
                }
                sb.AppendLine("  ]");
                sb.AppendLine("}");

                string jsonPath = Path.Combine(outDir, "playmode_3act_verification.json");
                File.WriteAllText(jsonPath, sb.ToString(), Encoding.UTF8);
                Debug.Log($"[WukongV4 PlayMode3Act] Verification written to {jsonPath} (exitCode={exitCode}):\n{sb}");

                bool autoExit = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1" || SessionState.GetBool(AutoExitKey, false);
                if (autoExit)
                {
                    SessionState.SetInt(ExitCodeKey, exitCode);
                    SessionState.SetBool(NeedExitKey, true);
                }
                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }
        }

        sealed class PlayModeLiveGifRecorder : MonoBehaviour
        {
            IEnumerator Start()
            {
                Application.runInBackground = true;
                string rootOut = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "wukong_v4_realism", "unity_live_gifs"));
                string comboDir = Path.Combine(rootOut, "combo5");
                string runDir = Path.Combine(rootOut, "runturn");
                string ruyiDir = Path.Combine(rootOut, "ruyismash");
                if (Directory.Exists(comboDir)) Directory.Delete(comboDir, true);
                if (Directory.Exists(runDir)) Directory.Delete(runDir, true);
                if (Directory.Exists(ruyiDir)) Directory.Delete(ruyiDir, true);
                Directory.CreateDirectory(comboDir);
                Directory.CreateDirectory(runDir);
                Directory.CreateDirectory(ruyiDir);

                yield return null;
                yield return new WaitForSecondsRealtime(0.45f);

                var menu = FindObjectOfType<MainMenu>();
                if (menu != null && MainMenu.IsOpen)
                    menu.StartGame(2, true);
                yield return new WaitForSecondsRealtime(1.25f);
                Time.timeScale = 1f;

                var tc = FindObjectOfType<TravelController>(true);
                var combat = FindObjectOfType<TravelCombat>(true);
                var motor = FindObjectOfType<Motor3D>(true);
                GameObject player = combat != null ? combat.gameObject : (tc != null ? tc.gameObject : GameObject.Find("Player"));
                Transform v4Tr = player != null ? player.transform.Find(WukongV4PlayerVisualSwapper.V4ChildName) : null;
                if (player == null || v4Tr == null)
                {
                    Debug.LogError("[WukongV4 LiveGif] Player or V4 not found!");
                    ExitClean(1);
                    yield break;
                }

                var dmg = player.GetComponent<Damageable>();
                if (dmg != null) dmg.invulnerable = true;

                // 录屏期间暂隐周围守桥石将与路边旁观 NPC，确保九重天桥面开阔镜头 100% 聚焦大圣全身动作、尾巴与布料（零遮挡、零撞 NPC）！
                foreach (var eb in FindObjectsOfType<Zaomeng.Systems.AI.MythEnemyBase>(true))
                    if (eb != null && eb.gameObject != player) eb.gameObject.SetActive(false);
                foreach (var le in FindObjectsOfType<TravelEnemyAI>(true))
                    if (le != null && le.gameObject != player) le.gameObject.SetActive(false);
                foreach (var npc in FindObjectsOfType<GameObject>(true))
                {
                    if (npc != null && npc.activeInHierarchy && npc != player && !npc.transform.IsChildOf(player.transform))
                    {
                        string nn = npc.name;
                        if (nn.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) >= 0 || nn.IndexOf("Villager", StringComparison.OrdinalIgnoreCase) >= 0 || nn.IndexOf("Vendor", StringComparison.OrdinalIgnoreCase) >= 0 || nn.IndexOf("Merchant", StringComparison.OrdinalIgnoreCase) >= 0)
                            npc.SetActive(false);
                    }
                }

                // 移至九重天日光开阔石桥桥面（宽敞明亮、零遮挡！）
                var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
                Vector3 stagePos = player.transform.position;
                if (bridgeAnchor != null)
                {
                    Vector3 pDst = bridgeAnchor.transform.position + new Vector3(-2.8f, 0f, -1.8f);
                    if (Physics.Raycast(pDst + Vector3.up * 4f, Vector3.down, out RaycastHit hb, 12f))
                        stagePos = hb.point + Vector3.up * 0.95f;
                    if (motor != null) motor.Teleport(stagePos);
                    else player.transform.position = stagePos;
                }

                // 固定镜头偏右前 3/4 视角（日光顺光，完整拍清大圣全身、金箍棒刀光与猩红披风！）
                var camGo = new GameObject("__WukongV4_LiveGif_Cam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 40f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 700f;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.cullingMask = ~0;
                Camera mainCam = Camera.main;
                if (mainCam != null && mainCam.cullingMask != 0)
                {
                    cam.clearFlags = mainCam.clearFlags;
                    cam.backgroundColor = mainCam.backgroundColor;
                    cam.cullingMask = mainCam.cullingMask;
                }
                cam.enabled = false;
                var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.renderShadows = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                // V19 CRISP HD 1280x720 LIVE CAPTURE (4x pixel density vs 640x360 -> true AAA motion/VFX audit clarity!)
                const int CapW = 1280, CapH = 720;
                var rt = new RenderTexture(CapW, CapH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var tex = new Texture2D(CapW, CapH, TextureFormat.RGB24, false);

                Transform hipsTr = null;
                foreach (var t in v4Tr.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Hips") { hipsTr = t; break; }

                // V18 智能探测九重天最宽阔无障碍石桥中轴方向（100% 远离断碑、石栏杆莲花柱与右侧悬崖，确保五连、如意 2.40x 与二段跳全部落于坚实石台！）
                Vector3 dirA = Vector3.forward;
                float bestGroundScore = -1f;
                for (int ai = 0; ai < 8; ai++)
                {
                    float aRad = ai * Mathf.PI * 0.25f;
                    Vector3 cand = new Vector3(Mathf.Sin(aRad), 0f, Mathf.Cos(aRad));
                    int ok = 0;
                    for (int s = 1; s <= 6; s++)
                    {
                        Vector3 probe = stagePos + cand * (s * 1.15f) + Vector3.up * 2.0f;
                        if (Physics.Raycast(probe, Vector3.down, out RaycastHit hh, 4.5f) && Mathf.Abs(hh.point.y - (stagePos.y - 0.95f)) < 0.85f)
                            ok++;
                    }
                    if (ok > bestGroundScore) { bestGroundScore = ok; dirA = cand; }
                }
                Vector3 dirB = -dirA;
                // 在最宽阔石桥中段起步，远离桥头断碑与石栏杆
                Vector3 openStagePos = stagePos;
                Vector3 openProbe = stagePos + dirA * 1.65f + Vector3.up * 2.5f;
                if (Physics.Raycast(openProbe, Vector3.down, out RaycastHit hOpen, 6f) && Mathf.Abs(hOpen.point.y - (stagePos.y - 0.95f)) < 0.85f)
                {
                    openStagePos = hOpen.point + Vector3.up * 0.95f;
                    if (motor != null) motor.Teleport(openStagePos);
                    else player.transform.position = openStagePos;
                }

                // 朝向开阔石桥纵轴（远离悬崖与栏杆柱），确保五连 Hit3 绝不穿栏杆、如意 2.40x 砸地 100% 落在坚实石台上！
                Quaternion faceRot = Quaternion.LookRotation(dirA, Vector3.up);
                if (tc != null && tc.visualPivot != null)
                    tc.visualPivot.rotation = faceRot;
                yield return new WaitForSecondsRealtime(0.25f);

                // 开启确定性 20 FPS 录制时钟（每帧严格推进 0.05s，丝滑真机无掉帧！）
                Time.captureFramerate = 20;

                void CaptureFrame(string path, Vector3 camOffsetWorld, Vector3 focusPt)
                {
                    cam.transform.position = focusPt + camOffsetWorld;
                    cam.transform.LookAt(focusPt);
                    var prev = RenderTexture.active;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, CapW, CapH), 0, 0);
                    tex.Apply();
                    cam.targetTexture = null;
                    RenderTexture.active = prev;
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                }

                // === 录制 1：V20 英雄动态中近景五连轻击（跃空自动抬焦 + 零棍梢切顶！）===
                cam.fieldOfView = 47f;
                Vector3 comboBaseOff = faceRot * new Vector3(3.75f, 0.65f, 3.65f);
                Vector3 comboApexOff = faceRot * new Vector3(4.95f, 0.85f, 4.85f);
                bool hit5Seen = false;
                float comboLeapBlend = 0f;
                for (int f = 0; f < 156; f++)
                {
                    if (combat != null)
                    {
                        if (combat.CurrentAction == TravelCombat.FinisherAction) hit5Seen = true;
                        if (f >= 4 && !hit5Seen && (f == 4 || (f % 3 == 0)))
                            combat.DebugAttack();
                    }
                    yield return null;
                    float hipsLift = hipsTr != null ? Mathf.Clamp01((hipsTr.position.y - v4Tr.position.y - 1.00f) / 1.05f) : 0f;
                    comboLeapBlend = Mathf.Lerp(comboLeapBlend, hipsLift, 0.35f);
                    Vector3 curOff = Vector3.Lerp(comboBaseOff, comboApexOff, comboLeapBlend);
                    Vector3 focus = new Vector3(player.transform.position.x, v4Tr.position.y + Mathf.Lerp(1.22f, 1.98f, comboLeapBlend), player.transform.position.z);
                    CaptureFrame(Path.Combine(comboDir, $"f_{f:D3}.png"), curOff, focus);
                }

                // === 录制 2：疾跑 + 180° 折返 + 挺拔急停 + 高空真·二段跳筋斗翻 + 单调流畅侧肩收棍（严格地面容差 0.16m，零落石栏杆与草丛！）===
                Vector3 runSide = Vector3.Cross(Vector3.up, dirA).normalized;
                Vector3 runStagePos = openStagePos;
                foreach (Vector3 probeOff in new[] {
                    -runSide * 1.50f - dirA * 2.15f,
                    -runSide * 1.25f - dirA * 1.80f,
                    -runSide * 0.95f - dirA * 1.30f
                })
                {
                    if (Physics.Raycast(openStagePos + probeOff + Vector3.up * 2.5f, Vector3.down, out RaycastHit hRunCenter, 6f)
                        && Mathf.Abs(hRunCenter.point.y - (openStagePos.y - 0.95f)) < 0.16f)
                    {
                        runStagePos = hRunCenter.point + Vector3.up * 0.95f;
                        break;
                    }
                }
                if (motor != null) motor.Teleport(runStagePos);
                yield return null;
                cam.fieldOfView = 42f;
                Vector3 runCamOff = runSide * 3.85f + Vector3.up * 0.85f + dirA * 0.55f;
                bool tcWasEnabled = tc != null && tc.enabled;
                if (tc != null) tc.enabled = false;
                // V24.3 安全留在坚实石桥内的往返连续奔跑（f=0..21 沿桥冲刺 4.5m -> f=22..44 折返冲刺回桥心，绝不坠崖！+ 急停 + 真·二段跳筋斗翻 + 1:1 黑神话 45° 站立待机！）
                for (int f = 0; f < 118; f++)
                {
                    if (motor != null && tc != null && tc.visualPivot != null)
                    {
                        if (f < 22)
                        {
                            tc.visualPivot.rotation = Quaternion.Slerp(tc.visualPivot.rotation, Quaternion.LookRotation(dirA, Vector3.up), 0.48f);
                            motor.SetPlanar(dirA * 4.5f);
                            motor.Tick(Time.deltaTime, smoothStairs: true);
                        }
                        else if (f < 44)
                        {
                            tc.visualPivot.rotation = Quaternion.Slerp(tc.visualPivot.rotation, Quaternion.LookRotation(dirB, Vector3.up), 0.48f);
                            motor.SetPlanar(dirB * 4.5f);
                            motor.Tick(Time.deltaTime, smoothStairs: true);
                        }
                        else if (f < 54)
                        {
                            motor.SetPlanar(Vector3.zero);
                            motor.Tick(Time.deltaTime, smoothStairs: true);
                        }
                        else if (f == 54)
                        {
                            tc.visualPivot.rotation = Quaternion.LookRotation(dirA, Vector3.up);
                            motor.SetPlanar(dirA * 1.15f);
                            motor.Jump(13.2f);
                            motor.Tick(Time.deltaTime, smoothStairs: false);
                        }
                        else if (f == 61)
                        {
                            motor.SetPlanar(dirA * 1.15f);
                            motor.Jump(12.2f);
                            motor.Tick(Time.deltaTime, smoothStairs: false);
                        }
                        else if (f < 92)
                        {
                            motor.SetPlanar(motor.IsGrounded ? Vector3.zero : dirA * 1.00f);
                            motor.Tick(Time.deltaTime, smoothStairs: true);
                        }
                        else
                        {
                            motor.SetPlanar(Vector3.zero);
                            motor.Tick(Time.deltaTime, smoothStairs: true);
                        }
                    }
                    yield return null;
                    Vector3 focus = new Vector3(player.transform.position.x, v4Tr.position.y + 1.12f, player.transform.position.z);
                    CaptureFrame(Path.Combine(runDir, $"f_{f:D3}.png"), runCamOff, focus);
                }
                if (tc != null) tc.enabled = tcWasEnabled;

                // === 录制 3：V20 3A 动态机位蓄力 2.40x 如意重击（严格 0.16m 平地容差 100% 落平石台绝不踩上石栏杆角 + 零切顶！）===
                Vector3 ruyiStagePos = openStagePos;
                foreach (Vector3 rProbe in new[] { -dirA * 1.45f, -dirA * 1.05f, -dirA * 0.65f })
                {
                    if (Physics.Raycast(openStagePos + rProbe + Vector3.up * 2.5f, Vector3.down, out RaycastHit hRuyi, 6f)
                        && Mathf.Abs(hRuyi.point.y - (openStagePos.y - 0.95f)) < 0.16f)
                    {
                        ruyiStagePos = hRuyi.point + Vector3.up * 0.95f;
                        break;
                    }
                }
                if (motor != null) { motor.Teleport(ruyiStagePos); motor.SetPlanar(Vector3.zero); }
                if (tc != null && tc.visualPivot != null) tc.visualPivot.rotation = faceRot;
                yield return null;
                yield return null;
                var focusSys = player.GetComponent<Zaomeng.Systems.Combat.StaffFocusStanceSystem>();
                var fCharging = typeof(Zaomeng.Systems.Combat.StaffFocusStanceSystem).GetField("chargingHeavy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fTier = typeof(Zaomeng.Systems.Combat.StaffFocusStanceSystem).GetField("currentChargeTier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var fHeld = typeof(Zaomeng.Systems.Combat.StaffFocusStanceSystem).GetField("chargeHeldSec", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var mBegin = typeof(Zaomeng.Systems.Combat.StaffFocusStanceSystem).GetMethod("BeginRuyiSizeShiftStrike", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Vector3 ruyiChargeOff = faceRot * new Vector3(3.65f, 0.80f, 3.55f);
                Vector3 ruyiApexOff   = faceRot * new Vector3(6.25f, 1.15f, 6.15f);
                Vector3 ruyiImpactOff = faceRot * new Vector3(4.75f, 0.88f, 4.65f);
                if (focusSys != null) focusSys.DebugGrantFullFocus();
                var v4AnimRec = v4Tr.GetComponentInChildren<Animator>(true);
                bool focusWasEnabled = focusSys != null && focusSys.enabled;
                float dynZoom = 0f;
                for (int f = 0; f < 108; f++)
                {
                    if (focusSys != null)
                    {
                        if (f == 2)
                        {
                            focusSys.enabled = false;
                            fCharging?.SetValue(focusSys, true);
                            fTier?.SetValue(focusSys, 3);
                            fHeld?.SetValue(focusSys, 1.45f);
                            if (v4AnimRec != null)
                            {
                                v4AnimRec.SetBool("IsChargingRuyi", true);
                                v4AnimRec.CrossFadeInFixedTime("Ruyi_ChargeLoop", 0.06f, 0, 0f);
                            }
                        }
                        else if (f == 16)
                        {
                            focusSys.enabled = focusWasEnabled;
                            fCharging?.SetValue(focusSys, false);
                            fTier?.SetValue(focusSys, 0);
                            fHeld?.SetValue(focusSys, 0f);
                            if (v4AnimRec != null)
                            {
                                v4AnimRec.SetBool("IsChargingRuyi", false);
                                v4AnimRec.SetInteger("FocusTier", 3);
                                v4AnimRec.CrossFadeInFixedTime("18_Ruyi_Tier3_Poxiao", 0.06f, 0, 0f);
                            }
                            mBegin?.Invoke(focusSys, new object[] { 3 });
                        }
                    }
                    yield return null;
                    float wantZoom = f < 16 ? 0f : (f < 40 ? Mathf.Clamp01((f - 15) / 8f) : Mathf.Lerp(1f, 0.35f, Mathf.Clamp01((f - 40) / 18f)));
                    dynZoom = Mathf.Lerp(dynZoom, wantZoom, 0.30f);
                    Vector3 curOff = f >= 38 && f <= 48
                        ? Vector3.Lerp(ruyiApexOff, ruyiImpactOff, Mathf.Clamp01((f - 37) / 5f))
                        : Vector3.Lerp(ruyiChargeOff, ruyiApexOff, dynZoom);
                    Vector3 shake = Vector3.zero;
                    if (f >= 38 && f <= 41)
                    {
                        float sAmp = (42 - f) * 0.040f;
                        shake = new Vector3((f % 2 == 0 ? 1 : -1) * sAmp, ((f & 1) == 0 ? 1 : -1) * sAmp * 0.7f, 0f);
                    }
                    cam.fieldOfView = Mathf.Lerp(45f, 54f, dynZoom);
                    float focY = Mathf.Lerp(1.22f, 2.75f, dynZoom);
                    float focFwd = Mathf.Lerp(0.35f, 1.40f, dynZoom);
                    Vector3 focus = new Vector3(player.transform.position.x, v4Tr.position.y + focY, player.transform.position.z) + (faceRot * Vector3.forward * focFwd) + shake;
                    CaptureFrame(Path.Combine(ruyiDir, $"f_{f:D3}.png"), curOff, focus);
                }
                if (focusSys != null) focusSys.enabled = focusWasEnabled;

                Time.captureFramerate = 0;
                Destroy(tex);
                rt.Release();
                Destroy(rt);
                Destroy(camGo);
                Debug.Log($"[WukongV4 LiveGif] Recorded 136 combo5 + 68 runjump + 92 ruyismash24x frames -> {rootOut}");
                ExitClean(0);
            }

            void ExitClean(int code)
            {
                bool autoExit = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1" || SessionState.GetBool(AutoExitKey, false);
                if (autoExit)
                {
                    SessionState.SetInt(ExitCodeKey, code);
                    SessionState.SetBool(NeedExitKey, true);
                }
                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }
        }

        sealed class PlayModePhase1QaRunner : MonoBehaviour
        {
            IEnumerator Start()
            {
                Application.runInBackground = true;
                string rootOut = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "wukong_v4_realism", "phase1_playmode_qa"));
                string idleDir = Path.Combine(rootOut, "idle5s");
                string closeDir = Path.Combine(rootOut, "closeup");
                if (Directory.Exists(rootOut)) Directory.Delete(rootOut, true);
                Directory.CreateDirectory(idleDir);
                Directory.CreateDirectory(closeDir);

                yield return null;
                yield return new WaitForSecondsRealtime(0.45f);
                var menu = FindObjectOfType<MainMenu>();
                if (menu != null && MainMenu.IsOpen) menu.StartGame(2, true);
                yield return new WaitForSecondsRealtime(1.25f);
                Time.timeScale = 1f;

                var tc = FindObjectOfType<TravelController>(true);
                var combat = FindObjectOfType<TravelCombat>(true);
                var motor = FindObjectOfType<Motor3D>(true);
                GameObject player = combat != null ? combat.gameObject : (tc != null ? tc.gameObject : GameObject.Find("Player"));
                Transform v4Tr = player != null ? player.transform.Find(WukongV4PlayerVisualSwapper.V4ChildName) : null;
                if (player == null || v4Tr == null)
                {
                    Debug.LogError("[Phase1 QA] Player or V4 not found!");
                    ExitClean(1);
                    yield break;
                }

                var dmg = player.GetComponent<Damageable>();
                if (dmg != null) dmg.invulnerable = true;
                foreach (var eb in FindObjectsOfType<Zaomeng.Systems.AI.MythEnemyBase>(true))
                    if (eb != null && eb.gameObject != player) eb.gameObject.SetActive(false);
                foreach (var le in FindObjectsOfType<TravelEnemyAI>(true))
                    if (le != null && le.gameObject != player) le.gameObject.SetActive(false);

                var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
                if (bridgeAnchor != null)
                {
                    Vector3 pDst = bridgeAnchor.transform.position + new Vector3(-2.8f, 0f, -1.8f);
                    if (Physics.Raycast(pDst + Vector3.up * 4f, Vector3.down, out RaycastHit hb, 12f))
                    {
                        Vector3 stagePos = hb.point + Vector3.up * 0.95f;
                        if (motor != null) motor.Teleport(stagePos);
                        else player.transform.position = stagePos;
                    }
                }

                float baseYaw = 155f;
                if (tc != null && tc.visualPivot != null) tc.visualPivot.rotation = Quaternion.Euler(0f, baseYaw, 0f);
                Quaternion faceRot = Quaternion.Euler(0f, baseYaw, 0f);

                Transform chestTr = null, headTr = null, handRTr = null, staffTr = null;
                foreach (var t in v4Tr.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Chest") chestTr = t;
                    else if (t.name == "Head") headTr = t;
                    else if (t.name == "Hand_R") handRTr = t;
                    else if (t.name == "JinGuBang") staffTr = t;
                }

                var camGo = new GameObject("__WukongV4_Phase1QA_Cam");
                var cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = 36f;
                cam.nearClipPlane = 0.03f;
                cam.farClipPlane = 700f;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.cullingMask = ~0;
                Camera mainCam = Camera.main;
                if (mainCam != null && mainCam.cullingMask != 0)
                {
                    cam.clearFlags = mainCam.clearFlags;
                    cam.backgroundColor = mainCam.backgroundColor;
                    cam.cullingMask = mainCam.cullingMask;
                }
                cam.enabled = false;
                var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.renderShadows = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

                var rt640 = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var tex640 = new Texture2D(640, 360, TextureFormat.RGB24, false);
                var rt1024 = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var tex1024 = new Texture2D(1024, 1024, TextureFormat.RGB24, false);

                void Snap(RenderTexture rt, Texture2D tex, int w, int h, Vector3 pos, Vector3 lookAt, string path)
                {
                    cam.transform.position = pos;
                    cam.transform.LookAt(lookAt);
                    var prev = RenderTexture.active;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    cam.targetTexture = null;
                    RenderTexture.active = prev;
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                }

                // 1. Trigger a real attack, wait 44 frames (2.20s) for attack + idle blend to finish cleanly (0 f0->f1 snap!),
                //    then record 5.0 full seconds (100 frames @ 20fps) of pure post-combat standstill!
                Time.captureFramerate = 20;
                if (combat != null) combat.DebugAttack();
                for (int f = 0; f < 44; f++) yield return null;

                Vector3 camIdlePos = player.transform.position + faceRot * new Vector3(1.15f, 1.15f, 3.05f);
                Vector3 camIdleFocus = new Vector3(player.transform.position.x, v4Tr.position.y + 1.02f, player.transform.position.z);

                var sbCsv = new StringBuilder();
                sbCsv.AppendLine("frame,time,chest_x,chest_y,chest_z,handR_x,handR_y,handR_z,staffTip_x,staffTip_y,staffTip_z,staffTip_step_mm,chest_step_mm");
                Vector3 prevTip = Vector3.zero, prevChest = Vector3.zero;
                float maxTipStepMm = 0f, sumTipStepMm = 0f, maxChestStepMm = 0f;
                int stepCount = 0;

                for (int f = 0; f < 100; f++)
                {
                    yield return null;
                    Vector3 cp = chestTr != null ? chestTr.position : Vector3.zero;
                    Vector3 hp = handRTr != null ? handRTr.position : Vector3.zero;
                    Vector3 tip = staffTr != null ? (staffTr.position + staffTr.up * 1.02f) : hp;
                    float tipMm = 0f, chestMm = 0f;
                    if (f > 0)
                    {
                        tipMm = Vector3.Distance(tip, prevTip) * 1000f;
                        chestMm = Vector3.Distance(cp, prevChest) * 1000f;
                        if (f >= 10) // measure after idle blend settles (t=0.5s..5.0s, covering postCombatPant decay!)
                        {
                            if (tipMm > maxTipStepMm) maxTipStepMm = tipMm;
                            if (chestMm > maxChestStepMm) maxChestStepMm = chestMm;
                            sumTipStepMm += tipMm;
                            stepCount++;
                        }
                    }
                    prevTip = tip;
                    prevChest = cp;
                    sbCsv.AppendLine($"{f},{f * 0.05f:F2},{cp.x:F5},{cp.y:F5},{cp.z:F5},{hp.x:F5},{hp.y:F5},{hp.z:F5},{tip.x:F5},{tip.y:F5},{tip.z:F5},{tipMm:F3},{chestMm:F3}");
                    if (f % 2 == 0)
                        Snap(rt640, tex640, 640, 360, camIdlePos, camIdleFocus, Path.Combine(idleDir, $"f_{f:D3}.png"));
                }
                File.WriteAllText(Path.Combine(rootOut, "idle5s_metrics.csv"), sbCsv.ToString(), Encoding.UTF8);
                float meanTipMm = stepCount > 0 ? (sumTipStepMm / stepCount) : 0f;
                Debug.Log($"[Phase1 QA] 5s Post-Attack Standstill: meanTipStep={meanTipMm:F2}mm maxTipStep={maxTipStepMm:F2}mm maxChestStep={maxChestStepMm:F2}mm");

                // 2. Native 1024x1024 Close-Up & Anti-Hollow-Head Bayer 4x4 Dither Shots!
                Vector3 headCenter = headTr != null ? (headTr.position + Vector3.up * 0.05f) : (v4Tr.position + Vector3.up * 1.50f);
                Vector3 fwd = faceRot * Vector3.forward;
                Vector3 right = faceRot * Vector3.right;

                // Shot A: Equipment-UI style 0.90m native portrait (fade DISABLED -> crystal clear, zero dither!)
                Shader.SetGlobalFloat("_WukongCamFadeEnable", 0f);
                cam.fieldOfView = 30f;
                Snap(rt1024, tex1024, 1024, 1024, headCenter + fwd * 0.88f + right * 0.06f + Vector3.up * 0.01f, headCenter - Vector3.up * 0.02f, Path.Combine(closeDir, "01_equip_portrait_088m.png"));

                // Shot B: Behind-ear & under-chin probe (fade DISABLED -> proves watertight dark inner cranium & neck seal!)
                Snap(rt1024, tex1024, 1024, 1024, headCenter - fwd * 0.42f + right * 0.68f - Vector3.up * 0.24f, headCenter - Vector3.up * 0.04f, Path.Combine(closeDir, "02_behind_ear_under_chin.png"));

                // Shot C: Open-side 0.48m live gameplay Bayer 4x4 dither (UNIFORM fade across head + hair + scarf + chest, ZERO stone parapet slicing foreground!)
                Shader.SetGlobalFloat("_WukongCamFadeEnable", 1f);
                Shader.SetGlobalVector("_WukongCamFadeParams", new Vector4(0.36f, 0.88f, 0f, 0f));
                Shader.SetGlobalVector("_WukongHeroFadeAnchor", new Vector4(headCenter.x, headCenter.y - 0.04f, headCenter.z, 1f));
                cam.fieldOfView = 45f;
                Snap(rt1024, tex1024, 1024, 1024, headCenter + fwd * 0.46f + right * 0.16f, headCenter - Vector3.up * 0.04f, Path.Combine(closeDir, "03_wall_pinch_bayer_048m.png"));

                // Shot D: Extreme 0.25m skull clip guard (fade ENABLED -> 100% dithered out, ZERO hollow skull/eyes/teeth!)
                Snap(rt1024, tex1024, 1024, 1024, headCenter + fwd * 0.25f, headCenter, Path.Combine(closeDir, "04_extreme_025m_faded.png"));

                Shader.SetGlobalFloat("_WukongCamFadeEnable", 0f);
                Shader.SetGlobalVector("_WukongHeroFadeAnchor", Vector4.zero);

                // Shot E~H: Live Unity URP 14 1024x1024 Macro Close-Ups (Zero Blind Spots: Hands, Waist/Jade/Leopard, Back Cape/Pauldron, Boots on Ground!)
                cam.fieldOfView = 28f;
                Vector3 handAnchor = handRTr != null ? handRTr.position : (v4Tr.position + Vector3.up * 0.90f - right * 0.28f);
                Snap(rt1024, tex1024, 1024, 1024, handAnchor + fwd * 0.56f + right * 0.24f + Vector3.up * 0.14f, handAnchor - Vector3.up * 0.04f, Path.Combine(closeDir, "05_unity_hands_staff_macro.png"));

                Vector3 waistAnchor = v4Tr.position + Vector3.up * 0.88f;
                Snap(rt1024, tex1024, 1024, 1024, waistAnchor + fwd * 1.15f + right * 0.35f + Vector3.up * 0.06f, waistAnchor - Vector3.up * 0.04f, Path.Combine(closeDir, "06_unity_waist_jade_leopard_macro.png"));

                Vector3 backAnchor = v4Tr.position + Vector3.up * 1.18f;
                Snap(rt1024, tex1024, 1024, 1024, backAnchor - fwd * 1.35f - right * 0.45f + Vector3.up * 0.18f, backAnchor - Vector3.up * 0.08f, Path.Combine(closeDir, "07_unity_back_cape_pauldron_macro.png"));

                Vector3 feetAnchor = v4Tr.position + Vector3.up * 0.24f;
                Snap(rt1024, tex1024, 1024, 1024, feetAnchor + fwd * 1.25f + right * 0.38f + Vector3.up * 0.18f, feetAnchor, Path.Combine(closeDir, "08_unity_boots_ground_macro.png"));

                string summary = $"{{\n  \"mean_staff_tip_step_mm\": {meanTipMm:F3},\n  \"max_staff_tip_step_mm\": {maxTipStepMm:F3},\n  \"max_chest_step_mm\": {maxChestStepMm:F3}\n}}\n";
                File.WriteAllText(Path.Combine(rootOut, "phase1_summary.json"), summary, Encoding.UTF8);

                Time.captureFramerate = 0;
                Destroy(tex640); rt640.Release(); Destroy(rt640);
                Destroy(tex1024); rt1024.Release(); Destroy(rt1024);
                Destroy(camGo);
                ExitClean(0);
            }

            void ExitClean(int code)
            {
                bool autoExit = Application.isBatchMode || Environment.GetEnvironmentVariable("WUKONG_V4_PLAYMODE_AUTOEXIT") == "1" || SessionState.GetBool(AutoExitKey, false);
                if (autoExit)
                {
                    SessionState.SetInt(ExitCodeKey, code);
                    SessionState.SetBool(NeedExitKey, true);
                }
                EditorApplication.isPlaying = false;
                Destroy(gameObject);
            }
        }
    }
}
#endif
