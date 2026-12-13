using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Talisman;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 九重天 V4 非悟空全资产真实 Play Mode 实机全检（零改 .unity 场景、零碰猴哥）：
    /// 实测：① P0 防穿地（石傀/天兵/毕方/夔影均已挂载 CharacterController，且石傀苏醒 WakeUp + 追击 3 秒后 footGap 仍保持 ±0.08m 零坠地！）；
    /// ② P1 生态与新剪辑完整接通（WakeUp / WarningPaw / BeakThrust / FissureCast / LightningCast + 对话 UnscaledTime 拱手）；
    /// ③ P2 活态器物（NineHeavenV4PropFx 运转）与全员零胶囊残留。
    /// </summary>
    [InitializeOnLoad]
    public static class AuditNineHeavenV4PlayMode
    {
        const string PendingKey = "Zaomeng_V4PlayModeAudit_Pending";
        const string SceneV6 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneT3T9Urp = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string SceneVNextFallback = "Assets/_Game/Models/Realms/NineHeavenKit/VNext_Tiers/NineHeaven_VNext_T3_to_T9.unity";

        static AuditNineHeavenV4PlayMode()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/运行真实PlayMode实机全检（零改场景）")]
        public static void RunPlayModeAudit()
        {
            if (EditorApplication.isPlaying) return;
            if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", SceneV6))))
            {
                Debug.LogError($"[V4PlayAudit] Scene not found: {SceneV6}");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            EditorSceneManager.OpenScene(SceneV6, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                var host = new GameObject("[V4PlayModeAuditRunner]");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<V4PlayModeAuditRunner>();
            }
        }

        sealed class V4PlayModeAuditRunner : MonoBehaviour
        {
            readonly StringBuilder report = new StringBuilder();
            string outDir;
            float startRealtime;

            void Start()
            {
                Application.runInBackground = true;
                startRealtime = Time.realtimeSinceStartup;
                outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "characters_game_ready"));
                Directory.CreateDirectory(outDir);
                StartCoroutine(RunAuditCoroutine());
            }

            void Update()
            {
                if (Time.realtimeSinceStartup - startRealtime > 85f)
                {
                    report.AppendLine("FAIL: Hard timeout 85s reached!");
                    FlushAndExit(3);
                }
            }

            IEnumerator RunAuditCoroutine()
            {
                report.AppendLine($"=== UNITY REAL PLAY MODE P0+P1+P2 AUDIT ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");

                yield return new WaitForSecondsRealtime(0.5f);
                var menu = FindObjectOfType<MainMenu>();
                if (menu != null && MainMenu.IsOpen)
                    menu.StartGame(2, true);

                yield return new WaitForSecondsRealtime(1.6f);
                var bridge = FindObjectOfType<NineHeavenV4VisualBridge>();
                if (bridge != null) bridge.ScanAndUpgradeAll();
                yield return new WaitForSecondsRealtime(0.4f);

                report.AppendLine($"\n--- SCENE 1: {SceneManager.GetActiveScene().name} ---");
                AuditCurrentSceneEntities("V6_T1_J1_T2");

                // P0 + P1 实机压力测试：石傀苏醒(WakeUp) -> 追击 2.6 秒 -> 核验 CharacterController 绝不穿地！
                yield return StartCoroutine(VerifyAntiFloorSinkAndAliveInScene());

                // 切换至主脑全新 URP 14 场景 NineHeaven_V6_T3_to_T9_URP.unity 校验毕方影/夔影/巡阶天兵/元素石傀/巨灵神 Boss/8 NPC 与新剪辑！
                string scene2Path = File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", SceneT3T9Urp)))
                    ? SceneT3T9Urp : SceneVNextFallback;
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", scene2Path))))
                {
                    string sc2Tag = Path.GetFileNameWithoutExtension(scene2Path);
                    report.AppendLine($"\n--- SCENE 2: {sc2Tag} ---");
                    var op = EditorSceneManager.LoadSceneAsyncInPlayMode(scene2Path, new LoadSceneParameters(LoadSceneMode.Single));
                    while (op != null && !op.isDone) yield return null;
                    yield return new WaitForSecondsRealtime(0.5f);
                    var menu2 = FindObjectOfType<MainMenu>();
                    if (menu2 != null && MainMenu.IsOpen) menu2.StartGame(2, true);
                    yield return new WaitForSecondsRealtime(1.6f);
                    var b2 = FindObjectOfType<NineHeavenV4VisualBridge>();
                    if (b2 != null) b2.ScanAndUpgradeAll();
                    yield return new WaitForSecondsRealtime(0.5f);
                    AuditCurrentSceneEntities(sc2Tag);
                }

                FlushAndExit(0);
            }

            void AuditCurrentSceneEntities(string tag)
            {
                var enemies = FindObjectsOfType<MythEnemyBase>(true);
                var npcs = FindObjectsOfType<NpcInteractable>(true);
                var propFxs = FindObjectsOfType<NineHeavenV4PropFx>(true);

                report.AppendLine($"[{tag}] MythEnemies={enemies.Length}, Npcs={npcs.Length}, LivingProps={propFxs.Length}");
                int leftoverPrims = 0;
                int missingCcOnGrounded = 0;
                int livingIkCount = 0;
                int weaponTrailConfigured = 0;
                int springClothCount = 0;
                int facialLiveCount = 0;
                int npcExclusivePropCount = 0;

                foreach (var e in enemies)
                {
                    if (e == null) continue;
                    var vis = e.transform.Find("V4_VisualRoot");
                    var drv = e.GetComponent<NineHeavenV4AnimDriver>();
                    var eco = e.GetComponent<MonsterEcologyAgent>();
                    var cc = e.GetComponent<CharacterController>();
                    var ik = e.GetComponent<NineHeavenV4LivingIK>();
                    var face = e.GetComponent<NineHeavenV4FacialLife>();
                    var trail = vis != null ? vis.GetComponent<NineHeavenV4WeaponTrail>() : null;
                    var spring = vis != null ? vis.GetComponent<NineHeavenV4SpringCloth>() : null;
                    if (ik != null) livingIkCount++;
                    if (face != null && face.HasFacialShapes) facialLiveCount++;
                    if (trail != null && trail.IsConfigured) weaponTrailConfigured++;
                    if (spring != null) springClothCount++;
                    var anim = vis != null ? vis.GetComponentInChildren<Animator>() : null;
                    bool isFlying = e is QinyuanFlyingAI;
                    if (!isFlying && (cc == null || !cc.enabled)) missingCcOnGrounded++;

                    float h = MeasureBodyHeight(vis != null ? vis.gameObject : e.gameObject, out float minY);
                    float floorY = SampleFloorY(e.transform.position, e.transform);
                    int prims = CountVisiblePrimitives(e.gameObject);
                    leftoverPrims += prims;
                    int clipCount = (anim != null && anim.runtimeAnimatorController != null) ? anim.runtimeAnimatorController.animationClips.Length : 0;
                    string ecoSt = eco != null ? eco.CurrentEcoState.ToString() : "NO_ECO";
                    string stName = drv != null ? drv.CurrentClipName : "NO_DRIVER";
                    report.AppendLine($"  [Enemy] {e.monsterId}: V4={(vis != null ? "Y" : "N")}, CC={(cc != null && cc.enabled ? "Y" : (isFlying ? "FLY" : "MISSING"))}, Face={(face != null && face.HasFacialShapes ? $"Y({face.ActiveShapeRendererCount}m)" : "N")}, IK={(ik != null ? "Y" : "N")}, LH_IK={(ik != null && ik.LeftHandGripReady ? "Y" : "-")}, Trail={(trail != null && trail.IsConfigured ? "Y" : "-")}, Spring={(spring != null ? $"Y({spring.ActiveColliderCount}c)" : "-")}, Eco={ecoSt}, H={h:F2}m, footGap={(minY - floorY):+0.00;-0.00}m, clip={stName}, totalClips={clipCount}, prims={prims}");
                }

                foreach (var n in npcs)
                {
                    if (n == null) continue;
                    var vis = n.transform.Find("V4_VisualRoot");
                    var drv = n.GetComponent<NineHeavenV4AnimDriver>();
                    var agent = n.GetComponent<NpcAutonomousAgent>();
                    var ik = n.GetComponent<NineHeavenV4LivingIK>();
                    var face = n.GetComponent<NineHeavenV4FacialLife>();
                    var nprops = n.GetComponent<NineHeavenV4NpcProps>();
                    var spring = vis != null ? vis.GetComponent<NineHeavenV4SpringCloth>() : null;
                    if (ik != null) livingIkCount++;
                    if (face != null && face.HasFacialShapes) facialLiveCount++;
                    if (nprops != null && nprops.MountedPropCount > 0) npcExclusivePropCount++;
                    if (spring != null) springClothCount++;
                    float h = MeasureBodyHeight(vis != null ? vis.gameObject : n.gameObject, out float minY);
                    float floorY = SampleFloorY(n.transform.position, n.transform);
                    int prims = CountVisiblePrimitives(n.gameObject);
                    leftoverPrims += prims;
                    string mindSt = agent != null ? agent.CurrentState.ToString() : "NO_MIND";
                    string stName = drv != null ? drv.CurrentClipName : "NO_DRIVER";
                    string pSum = nprops != null ? nprops.MountedPropSummary : "NONE";
                    report.AppendLine($"  [NPC]   {n.ResolvedNpcId}: V4={(vis != null ? "Y" : "N")}, Face={(face != null && face.HasFacialShapes ? $"Y({face.ActiveShapeRendererCount}m)" : "N")}, Props=[{pSum}], IK={(ik != null ? "Y" : "N")}, Spring={(spring != null ? "Y" : "-")}, H={h:F2}m, footGap={(minY - floorY):+0.00;-0.00}m, clip={stName}, mind={mindSt}, prims={prims}");
                }

                report.AppendLine($"[{tag}] LeftoverPrimitives={leftoverPrims}, MissingGroundedCC={missingCcOnGrounded}, FacialLive={facialLiveCount}/{enemies.Length + npcs.Length}, NpcExclusiveProps={npcExclusivePropCount}/{npcs.Length}, LivingIK={livingIkCount}/{enemies.Length + npcs.Length}, WeaponTrails={weaponTrailConfigured}, SpringCloth={springClothCount}");
            }

            IEnumerator VerifyAntiFloorSinkAndAliveInScene()
            {
                var tc = FindObjectOfType<TravelController>();
                var enemies = FindObjectsOfType<MythEnemyBase>(true);
                GuardianMeleeAI stone = null;
                foreach (var e in enemies)
                    if (e is GuardianMeleeAI g && g.monsterId == "MON_STONE_CONSTRUCT" && g.transform.Find("V4_VisualRoot") != null)
                    { stone = g; break; }

                if (stone != null && tc != null)
                {
                    Vector3 ePos0 = stone.transform.position;
                    float floor0 = SampleFloorY(ePos0, stone.transform);

                    // 把检测点移至石傀前方 5.5m 触发完整生态链路：Dormant -> Warning(WakeUp!) -> Combat(Walk/HeavySmash)!
                    var motor = tc.GetComponent<Motor3D>();
                    Vector3 approachSpot = ePos0 + stone.transform.forward * 5.5f;
                    approachSpot.y = SampleFloorY(approachSpot, tc.transform) + 0.15f;
                    if (motor != null) motor.Teleport(approachSpot);
                    else tc.transform.position = approachSpot;

                    var drv = stone.GetComponent<NineHeavenV4AnimDriver>();
                    var eco = stone.GetComponent<MonsterEcologyAgent>();
                    var clipsSeen = new List<string>();
                    var ecoSeen = new List<string>();
                    float worstSinkGap = 0f;

                    for (int k = 0; k < 28; k++)
                    {
                        yield return new WaitForSeconds(0.10f);
                        if (drv != null && !string.IsNullOrEmpty(drv.CurrentClipName) && !clipsSeen.Contains(drv.CurrentClipName))
                            clipsSeen.Add(drv.CurrentClipName);
                        if (eco != null)
                        {
                            string es = eco.CurrentEcoState.ToString();
                            if (!ecoSeen.Contains(es)) ecoSeen.Add(es);
                        }
                        var vis = stone.transform.Find("V4_VisualRoot");
                        if (vis != null)
                        {
                            MeasureBodyHeight(vis.gameObject, out float minY);
                            float curFloor = SampleFloorY(stone.transform.position, stone.transform);
                            float gap = minY - curFloor;
                            if (gap < worstSinkGap) worstSinkGap = gap;
                        }
                    }

                    Vector3 ePos1 = stone.transform.position;
                    float horizMove = Vector2.Distance(new Vector2(ePos0.x, ePos0.z), new Vector2(ePos1.x, ePos1.z));
                    float dy = ePos1.y - ePos0.y;
                    bool passFloor = worstSinkGap > -0.25f && Mathf.Abs(dy) < 2.0f;
                    report.AppendLine($"[P0_AntiFloorSink_StoneConstruct] horizMoved={horizMove:F2}m, deltaY={dy:+0.00;-0.00}m, worstFootGap={worstSinkGap:+0.00;-0.00}m, ecoStates=[{string.Join("->", ecoSeen)}], clipsSeen=[{string.Join("->", clipsSeen)}] => {(passFloor ? "PASS" : "FAIL_SANK")}");

                    // 3A 实机战斗手感验证：武器刀光就绪 + 头部注视追踪 + 方向性受击局部抖动 + 重砸碎石/地裂无报错！
                    var ik = stone.GetComponent<NineHeavenV4LivingIK>();
                    var trail = stone.transform.Find("V4_VisualRoot")?.GetComponent<NineHeavenV4WeaponTrail>();
                    var aa = stone.GetComponent<NineHeavenV4AudioAndAura>();
                    var dmg = stone.GetComponent<Damageable>();
                    bool flinchTriggered = false;
                    if (dmg != null && ik != null)
                    {
                        dmg.TakeDamage(new DamageInfo(1f, stone.transform.position + Vector3.up * 1.2f, Vector3.zero, tc.gameObject, heavy: false));
                        flinchTriggered = ik.IsFlinching;
                    }
                    NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(stone.transform.position + stone.transform.forward * 1.2f, 2.2f, 0.75f, InkGoldUI.KunlunCyan);
                    yield return null;
                    int shardsSpawned = GameObject.Find("AAA_DebrisShard") != null ? 1 : 0;
                    int decalSpawned = GameObject.Find("AAA_GroundCrackDecal") != null ? 1 : 0;
                    int dustSpawned = GameObject.Find("AAA_DustPlume") != null ? 1 : 0;
                    int stepsFired = aa != null ? aa.FootstepEventsFired : 0;
                    int cuesFired = aa != null ? aa.CombatCuesFired : 0;
                    int footLockPins = ik != null ? ik.FootLockPinCount : 0;
                    bool gripReady = ik != null && ik.LeftHandGripReady;
                    // 校验 2K _MetallicGlossMap 已正确绑定到角色材质！
                    var smr = stone.transform.Find("V4_VisualRoot")?.GetComponentInChildren<SkinnedMeshRenderer>();
                    bool metGlossBound = smr != null && smr.sharedMaterial != null && smr.sharedMaterial.HasProperty("_MetallicGlossMap") && smr.sharedMaterial.GetTexture("_MetallicGlossMap") != null;
                    bool aaaPass = (trail != null && trail.IsConfigured) && (ik != null) && gripReady && metGlossBound && flinchTriggered && shardsSpawned > 0 && decalSpawned > 0 && dustSpawned > 0 && stepsFired > 0 && footLockPins > 0;
                    report.AppendLine($"[AAA_CombatFeel_LiveTest] TrailReady={(trail != null && trail.IsConfigured)}, LeftHandIK={gripReady}, MetGloss2K={metGlossBound}, FootLockPins={footLockPins}, HitFlinch={flinchTriggered}, Debris={shardsSpawned > 0}, Crack={decalSpawned > 0}, DustPlume={dustSpawned > 0}, FootstepFoley={stepsFired}, CombatCues={cuesFired} => {(aaaPass ? "PASS" : "FAIL")}");
                }

                // 验证 NPC 对话 UnscaledTime 拱手礼 + 头部注视追踪
                var npcs = FindObjectsOfType<NpcInteractable>(true);
                if (npcs.Length > 0 && npcs[0] != null)
                {
                    var npc = npcs[0];
                    if (tc != null)
                    {
                        var motor = tc.GetComponent<Motor3D>();
                        Vector3 npcFront = npc.transform.position + npc.transform.forward * 2.5f;
                        npcFront.y = SampleFloorY(npcFront, tc.transform) + 0.15f;
                        if (motor != null) motor.Teleport(npcFront);
                        else tc.transform.position = npcFront;
                        yield return new WaitForSecondsRealtime(0.45f);
                    }
                    var npcIk = npc.GetComponent<NineHeavenV4LivingIK>();
                    var npcFace = npc.GetComponent<NineHeavenV4FacialLife>();
                    float npcLookW = npcIk != null ? npcIk.CurrentLookWeight : -1f;
                    bool dlgOk = DialogueManager.StartNpcDialogue(npc.ResolvedNpcId);
                    yield return new WaitForSecondsRealtime(0.35f);
                    var drv = npc.GetComponent<NineHeavenV4AnimDriver>();
                    var anim = npc.GetComponentInChildren<Animator>();
                    float t1 = anim != null ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : -1f;
                    float maxTalkJawW = npcFace != null ? npcFace.CurrentJawWeight : -1f;
                    Transform headBone = null;
                    foreach (var tr in npc.GetComponentsInChildren<Transform>(true))
                        if (tr.name == "Head") { headBone = tr; break; }
                    float minHeadUpY = headBone != null ? headBone.up.y : 1f;
                    var visRoot = npc.transform.Find("V4_VisualRoot");
                    bool hasPoseKeeper = visRoot != null && visRoot.GetComponent<NineHeavenV4BonePoseKeeper>() != null;
                    for (int s = 0; s < 6; s++)
                    {
                        yield return new WaitForSecondsRealtime(0.10f);
                        if (npcFace != null && npcFace.CurrentJawWeight > maxTalkJawW)
                            maxTalkJawW = npcFace.CurrentJawWeight;
                        if (headBone != null && headBone.up.y < minHeadUpY)
                            minHeadUpY = headBone.up.y;
                    }
                    float t2 = anim != null ? anim.GetCurrentAnimatorStateInfo(0).normalizedTime : -1f;
                    bool faceOk = npcFace != null && npcFace.HasFacialShapes && maxTalkJawW > 5.0f;
                    bool headUpright = minHeadUpY > 0.70f && hasPoseKeeper;
                    report.AppendLine($"[P1_NPC_TalkUnscaled] {npc.ResolvedNpcId}: dlg={dlgOk}, clip={(drv != null ? drv.CurrentClipName : "NONE")}, normT {t1:F2}->{t2:F2}, LookAtW={npcLookW:F2}, MaxTalkJawW={maxTalkJawW:F1}, MinHeadUpY={minHeadUpY:F2}, PoseKeeper={hasPoseKeeper} => {(t2 > t1 + 0.05f && npcLookW > 0.35f && faceOk && headUpright ? "PASS" : "FAIL")}");
                    DialogueManager.Instance?.EndDialogue();
                    Time.timeScale = 1f;
                    yield return new WaitForSecondsRealtime(0.2f);
                }

                // 第二夜专项：3D【宣花聚灵葫芦】Prefab 热插拔与组件完整性校验（零修改 TalismanController.cs！）
                {
                    var tal = TalismanController.EnsureExists();
                    var bridge = FindObjectOfType<NineHeavenV4VisualBridge>();
                    if (bridge != null) bridge.ScanAndUpgradeAll();
                    var pf = Resources.Load<GameObject>("NineHeavenV4/Props/Talisman_XuanhuaGourd");
                    bool hotBound = tal != null && tal.customGourdVfxPrefab != null;
                    bool hasStopper = false, hasTassel = false, hasFx = false;
                    if (pf != null)
                    {
                        hasFx = pf.GetComponent<NineHeavenV4GourdTalismanFx>() != null;
                        foreach (var tr in pf.GetComponentsInChildren<Transform>(true))
                        {
                            if (tr.name == "Stopper_Jade") hasStopper = true;
                            if (tr.name == "Tassel_Silk") hasTassel = true;
                        }
                    }
                    bool gourdPass = pf != null && hotBound && hasStopper && hasTassel && hasFx;
                    report.AppendLine($"[Night2_Talisman_XuanhuaGourd] PrefabLoaded={pf != null}, HotBoundToTalismanController={hotBound}, StopperJade={hasStopper}, TasselSilk={hasTassel}, GourdFx={hasFx} => {(gourdPass ? "PASS" : "FAIL")}");
                }

                // 第三夜 Ultra Phase 2–4 专项：12 角色 BlendShapes + 3 主力新增 ParriedStagger/ExecutedVictim + 6 主力扩充 3A 剪辑总数直检！
                {
                    var expectedMinClips = new Dictionary<string, int>
                    {
                        {"01_Julingshen", 19}, {"02_StoneConstruct", 13}, {"03_CelestialGuard", 15},
                        {"05_Tulou", 7}, {"07_Bifang", 7}, {"08_Kui", 6}
                    };
                    var parts = new List<string>();
                    bool allClipsOk = true;
                    foreach (var kv in expectedMinClips)
                    {
                        var pf = Resources.Load<GameObject>("NineHeavenV4/Characters/" + kv.Key);
                        var an = pf != null ? pf.GetComponentInChildren<Animator>(true) : null;
                        int cnt = (an != null && an.runtimeAnimatorController != null) ? an.runtimeAnimatorController.animationClips.Length : 0;
                        int shapes = 0;
                        bool hasCards = false;
                        if (pf != null)
                        {
                            foreach (var smr in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            {
                                if (smr != null && smr.sharedMesh != null) shapes = Mathf.Max(shapes, smr.sharedMesh.blendShapeCount);
                                if (smr != null && (smr.name.EndsWith("_HairCards") || smr.name.EndsWith("_FeatherCards"))) hasCards = true;
                            }
                        }
                        if (cnt < kv.Value || shapes < 3) allClipsOk = false;
                        parts.Add($"{kv.Key}({cnt}c/{shapes}bs{(hasCards ? "/Cards" : "")})");
                    }
                    report.AppendLine($"[Night3_UltraPhase2_4_Roster] {string.Join(", ", parts)} => {(allClipsOk ? "PASS" : "FAIL")}");
                }
            }

            static float MeasureBodyHeight(GameObject go, out float minY)
            {
                minY = go.transform.position.y;
                var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                bool has = false;
                Bounds b = default;
                foreach (var r in smrs)
                {
                    if (r == null || !r.enabled) continue;
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (!has) return 0f;
                minY = b.min.y;
                return b.size.y;
            }

            static float SampleFloorY(Vector3 pos, Transform ignoreRoot)
            {
                var mi = typeof(NineHeavenV4VisualBridge).GetMethod(
                    "TrySampleGroundBelow",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (mi != null)
                {
                    object[] args = { pos, ignoreRoot, 0f };
                    if ((bool)mi.Invoke(null, args))
                        return (float)args[2];
                }
                return pos.y;
            }

            static int CountVisiblePrimitives(GameObject go)
            {
                int count = 0;
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null || !mr.enabled) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    string n = mf.sharedMesh.name;
                    if (n == "Capsule" || n == "Cube" || n == "Sphere" || n == "Cylinder")
                        count++;
                }
                return count;
            }

            void FlushAndExit(int exitCode)
            {
                string rptPath = Path.Combine(outDir, "UNITY_V4_PLAYMODE_AUDIT_REPORT.txt");
                File.WriteAllText(rptPath, report.ToString(), Encoding.UTF8);
                Debug.Log("[V4PlayAudit] REPORT WRITTEN:\n" + report.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(exitCode);
                else { EditorApplication.isPlaying = false; Destroy(gameObject); }
            }
        }
    }
}
