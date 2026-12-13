using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.NpcMind;

namespace Zaomeng.Systems
{
    public sealed class SceneBindReport
    {
        public int totalSceneAnchors;
        public int boundNpcs;
        public int boundInteractables;
        public int boundMonsters;
        public int skippedExisting;
        public readonly List<string> boundSummary = new List<string>();
        public readonly List<string> missingAnchors = new List<string>();
    }

    /// <summary>
    /// 主脑一键自动装配桥（NineHeavenSceneBinder）：
    /// 扫描场景中全部 WorldAnchor，按 anchorId 匹配 map_tiers / dialogues / interactables / bestiary，
    /// 在绝不覆盖主脑已摆好模型与脚本的前提下，自动挂载对应交互/NPC/秘境 Boss AI/生态组件或生成清晰命名的占位挂载点，
    /// 并输出「已绑定 / 已存在跳过 / 待主脑补锚点」诊断日志。
    /// </summary>
    public sealed class NineHeavenSceneBinder : MonoBehaviour
    {
        [Header("运行时自动装配（场景加载时执行一次，幂等且不覆盖已有组件）")]
        public bool autoBindOnStart = true;
        public bool logDiagnosticSummary = true;

        public static SceneBindReport LastReport { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            LastReport = null;
        }

        void Start()
        {
            if (autoBindOnStart)
            {
                EnsurePlayableScaffoldForUrpScene(SceneManager.GetActiveScene());
                BindCurrentScene(logDiagnosticSummary);
            }
        }

        /// <summary>
        /// 保证 NineHeaven_V6_T3_to_T9_URP 等未预放玩家控制器的候选 URP 场景在运行时 100% 自动初始化玩家、战斗、HUD 与相机（零磁盘场景改动）。
        /// </summary>
        public static bool EnsurePlayableScaffoldForUrpScene(Scene scene)
        {
            if (!scene.IsValid()) return false;
            bool isNineHeavenUrp = scene.name.IndexOf("NineHeaven", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isNineHeavenUrp) return false;

            var tc = FindObjectOfType<TravelController>();
            if (tc == null)
            {
                Vector3 spawnPos = ResolvePreferredSpawnPosition(scene);
                var playerGo = GameObject.Find("Player") ?? new GameObject("Player");
                playerGo.transform.position = spawnPos;
                var cc = playerGo.GetComponent<CharacterController>() ?? playerGo.AddComponent<CharacterController>();
                cc.height = 1.75f;
                cc.radius = 0.36f;
                cc.center = new Vector3(0f, 0.88f, 0f);

                if (playerGo.GetComponent<Damageable>() == null) playerGo.AddComponent<Damageable>();
                if (playerGo.GetComponent<ManaPool>() == null) playerGo.AddComponent<ManaPool>();
                if (playerGo.GetComponent<PlayerStats>() == null) playerGo.AddComponent<PlayerStats>();
                if (playerGo.GetComponent<Motor3D>() == null) playerGo.AddComponent<Motor3D>();
                if (playerGo.GetComponent<TravelCombat>() == null) playerGo.AddComponent<TravelCombat>();
                if (playerGo.GetComponent<WukongNativeVisual>() == null) playerGo.AddComponent<WukongNativeVisual>();
                if (playerGo.GetComponent<WukongFacialController>() == null) playerGo.AddComponent<WukongFacialController>();
                tc = playerGo.AddComponent<TravelController>();

                var cam = Camera.main ?? FindObjectOfType<Camera>();
                if (cam != null)
                {
                    var tpc = cam.GetComponent<ThirdPersonCamera>() ?? cam.gameObject.AddComponent<ThirdPersonCamera>();
                    tpc.target = playerGo.transform;
                    tpc.Snap();
                }
                Debug.Log($"[NineHeavenSceneBinder] 已为候选 URP 场景 '{scene.name}' 自动装配运行时主角控制器 @ {spawnPos}");
            }

            if (FindObjectOfType<GameFlow>() == null)
            {
                var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
                var gf = host.AddComponent<GameFlow>();
                gf.player = tc != null ? tc.GetComponent<Damageable>() : null;
            }
            if (FindObjectOfType<CombatHUD>() == null)
            {
                var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
                var hud = host.AddComponent<CombatHUD>();
                hud.player = tc != null ? tc.GetComponent<Damageable>() : null;
                hud.mana = tc != null ? tc.GetComponent<ManaPool>() : null;
                hud.combat = tc != null ? tc.GetComponent<TravelCombat>() : null;
            }

            MapDataCatalog.EnsureLoaded();
            return tc != null;
        }

        static Vector3 ResolvePreferredSpawnPosition(Scene scene)
        {
            var anchors = FindObjectsOfType<WorldAnchor>(true);
            bool preferT3 = scene.name.IndexOf("T3", StringComparison.OrdinalIgnoreCase) >= 0;
            WorldAnchor fallback = null;
            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                if (a == null || string.IsNullOrEmpty(a.anchorId)) continue;
                if (fallback == null) fallback = a;
                if (preferT3 && a.anchorId.StartsWith("T3_", StringComparison.OrdinalIgnoreCase))
                    return a.transform.position + Vector3.up * 0.4f;
                if (!preferT3 && a.anchorId.StartsWith("T1_", StringComparison.OrdinalIgnoreCase))
                    return a.transform.position + Vector3.up * 0.4f;
            }
            return fallback != null ? (fallback.transform.position + Vector3.up * 0.4f) : new Vector3(0f, 1.5f, 0f);
        }

        [ContextMenu("立即按 WorldAnchor 一键装配当前场景")]
        public void BindFromContextMenu()
        {
            BindCurrentScene(true);
        }

        public static SceneBindReport BindCurrentScene(bool logReport = true)
        {
            MapDataCatalog.EnsureLoaded();
            DialogueCatalog.EnsureLoaded();
            InteractableDataCatalog.EnsureLoaded();
            BestiaryCatalog.EnsureLoaded();
            MonsterEcologyCatalog.EnsureLoaded();

            var report = new SceneBindReport();

            // 1. 收集场景全部 WorldAnchor（含非激活）
            var anchorsById = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            var sceneAnchors = FindObjectsOfType<WorldAnchor>(true);
            for (int i = 0; i < sceneAnchors.Length; i++)
            {
                var a = sceneAnchors[i];
                if (a == null || string.IsNullOrEmpty(a.anchorId)) continue;
                WorldAnchorRegistry.Register(a);
                anchorsById[a.anchorId] = a;
            }
            report.totalSceneAnchors = anchorsById.Count;

            // 2. 匹配 NPC（dialogues_nine_heaven.json）
            var existingNpcs = FindObjectsOfType<NpcInteractable>(true);
            var npcs = DialogueCatalog.AllNpcs;
            for (int i = 0; i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc == null || string.IsNullOrEmpty(npc.anchorId)) continue;

                if (HasExistingNpc(existingNpcs, npc.id))
                {
                    report.skippedExisting++;
                    continue;
                }

                if (!anchorsById.TryGetValue(npc.anchorId, out var anchor))
                {
                    report.missingAnchors.Add($"[NPC] {npc.name} ({npc.id}) -> 缺锚点 {npc.anchorId}");
                    continue;
                }

                var targetGo = EnsureMountPoint(anchor.transform, $"[AutoBound_NPC] {npc.name} ({npc.id})", out bool wasCreated);
                if (wasCreated) targetGo.SetActive(false);

                var comp = targetGo.GetComponent<NpcInteractable>() ?? targetGo.AddComponent<NpcInteractable>();
                comp.npcId = npc.id;
                comp.zoneId = npc.zoneId;
                comp.anchorId = npc.anchorId;
                comp.displayName = npc.name;

                var mind = targetGo.GetComponent<NpcAutonomousAgent>() ?? targetGo.AddComponent<NpcAutonomousAgent>();
                mind.npcId = npc.id;

                if (wasCreated) targetGo.SetActive(true);

                report.boundNpcs++;
                report.boundSummary.Add($"NPC:{npc.id}@{npc.anchorId}");
            }

            // 3. 匹配 58 个交互物（interactables_nine_heaven.json）
            var interactables = InteractableDataCatalog.All;
            var existingShrines = FindObjectsOfType<ShrineWaypointInteractable>(true);
            var existingCollectibles = FindObjectsOfType<CollectibleInteractable>(true);
            var existingMechs = FindObjectsOfType<MechanismInteractable>(true);
            var existingInspects = FindObjectsOfType<InspectableInteractable>(true);
            var existingHittables = FindObjectsOfType<HittableWorldProp>(true);

            for (int i = 0; i < interactables.Count; i++)
            {
                var def = interactables[i];
                if (def == null || string.IsNullOrEmpty(def.anchorId)) continue;
                if (def.componentType == "NpcInteractable") continue; // 已在 NPC 阶段处理

                if (HasExistingInteractable(def.id, existingShrines, existingCollectibles, existingMechs, existingInspects, existingHittables))
                {
                    report.skippedExisting++;
                    continue;
                }

                if (!anchorsById.TryGetValue(def.anchorId, out var anchor))
                {
                    report.missingAnchors.Add($"[{def.componentType}] {def.displayName} ({def.id}) -> 缺锚点 {def.anchorId}");
                    continue;
                }

                if (BindInteractableAtAnchor(anchor.transform, def))
                {
                    report.boundInteractables++;
                    report.boundSummary.Add($"{def.componentType}:{def.id}@{def.anchorId}");
                }
            }

            // 4. 匹配秘境彩蛋 Boss 与终局 Boss（bestiary_nine_heaven.json 的 secretAreaAnchor / 终局锚点）
            var existingMonsters = FindObjectsOfType<MythEnemyBase>(true);
            var monsters = BestiaryCatalog.All;
            for (int i = 0; i < monsters.Count; i++)
            {
                var mon = monsters[i];
                if (mon == null) continue;

                string targetAnchorId = mon.GetExt("secretAreaAnchor");
                if (string.IsNullOrEmpty(targetAnchorId) && mon.IsBoss)
                    targetAnchorId = "T9_A04_BossArena";
                if (string.IsNullOrEmpty(targetAnchorId)) continue;

                if (HasExistingMonster(existingMonsters, mon.id))
                {
                    report.skippedExisting++;
                    continue;
                }

                if (!anchorsById.TryGetValue(targetAnchorId, out var anchor))
                {
                    report.missingAnchors.Add($"[Boss] {mon.name} ({mon.id}) -> 缺锚点 {targetAnchorId}");
                    continue;
                }

                var mount = EnsureMountPoint(anchor.transform, $"[AutoBound_Monster] {mon.name} ({mon.id})", out bool wasCreated);
                if (wasCreated) mount.SetActive(false);
                AttachMonsterComponents(mount, mon);
                if (wasCreated) mount.SetActive(true);
                report.boundMonsters++;
                report.boundSummary.Add($"Monster:{mon.id}@{targetAnchorId}");
            }

            LastReport = report;
            if (logReport)
                LogReport(report);

            return report;
        }

        static GameObject EnsureMountPoint(Transform anchorTransform, string childName, out bool created)
        {
            var existing = anchorTransform.Find(childName);
            if (existing != null)
            {
                created = false;
                return existing.gameObject;
            }

            var go = new GameObject(childName);
            go.transform.SetParent(anchorTransform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            created = true;
            return go;
        }

        static bool BindInteractableAtAnchor(Transform anchorTr, InteractableDef def)
        {
            var mount = EnsureMountPoint(anchorTr, $"[AutoBound_{def.componentType}] {def.displayName} ({def.id})", out bool wasCreated);
            if (wasCreated) mount.SetActive(false);
            bool ok = false;
            switch (def.componentType)
            {
                case "ShrineWaypointInteractable":
                {
                    var c = mount.GetComponent<ShrineWaypointInteractable>() ?? mount.AddComponent<ShrineWaypointInteractable>();
                    c.interactableId = def.id;
                    ok = true;
                    break;
                }
                case "CollectibleInteractable":
                {
                    var c = mount.GetComponent<CollectibleInteractable>() ?? mount.AddComponent<CollectibleInteractable>();
                    c.interactableId = def.id;
                    ok = true;
                    break;
                }
                case "MechanismInteractable":
                {
                    var c = mount.GetComponent<MechanismInteractable>() ?? mount.AddComponent<MechanismInteractable>();
                    c.interactableId = def.id;
                    ok = true;
                    break;
                }
                case "InspectableInteractable":
                {
                    var c = mount.GetComponent<InspectableInteractable>() ?? mount.AddComponent<InspectableInteractable>();
                    c.interactableId = def.id;
                    ok = true;
                    break;
                }
                case "HittableWorldProp":
                {
                    var c = mount.GetComponent<HittableWorldProp>() ?? mount.AddComponent<HittableWorldProp>();
                    c.interactableId = def.id;
                    if (mount.GetComponent<Collider>() == null)
                    {
                        var bc = mount.AddComponent<BoxCollider>();
                        bc.center = Vector3.up * 0.9f;
                        bc.size = new Vector3(1.1f, 1.8f, 1.1f);
                    }
                    ok = true;
                    break;
                }
            }
            if (wasCreated) mount.SetActive(true);
            return ok;
        }

        static void AttachMonsterComponents(GameObject go, MonsterDef mon)
        {
            string arch = mon.GetExt("aiArchetype");
            MythEnemyBase ai = go.GetComponent<MythEnemyBase>();
            if (ai == null)
            {
                switch (arch)
                {
                    case "FlyingSwoop":
                    case "MiniBossAerial":
                        ai = go.AddComponent<QinyuanFlyingAI>();
                        break;
                    case "HeavyCharger":
                    case "MiniBossCharger":
                        ai = go.AddComponent<TulouChargerAI>();
                        break;
                    case "MiniBossFireRanged":
                        ai = go.AddComponent<BifangEmberAI>();
                        break;
                    case "MiniBossThunder":
                        ai = go.AddComponent<KuiThunderAI>();
                        break;
                    case "FinalBossGiantVanguard":
                        ai = go.AddComponent<JulingshenBossAI>();
                        break;
                    default:
                        ai = go.AddComponent<GuardianMeleeAI>();
                        break;
                }
            }
            ai.monsterId = mon.id;

            if (go.GetComponent<MonsterEcologyAgent>() == null)
            {
                var eco = go.AddComponent<MonsterEcologyAgent>();
                eco.overrideMonsterId = mon.id;
            }

            if (go.GetComponent<Collider>() == null)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                float h = mon.heightM > 0.5f ? mon.heightM : 2.1f;
                cap.height = h;
                cap.radius = Mathf.Clamp(h * 0.25f, 0.45f, 1.2f);
                cap.center = new Vector3(0f, h * 0.5f, 0f);
            }
        }

        static bool HasExistingNpc(NpcInteractable[] list, string npcId)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] != null && list[i].npcId == npcId) return true;
            return false;
        }

        static bool HasExistingMonster(MythEnemyBase[] list, string monsterId)
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] != null && list[i].monsterId == monsterId) return true;
            return false;
        }

        static bool HasExistingInteractable(string id,
            ShrineWaypointInteractable[] shrines, CollectibleInteractable[] collects,
            MechanismInteractable[] mechs, InspectableInteractable[] inspects, HittableWorldProp[] hittables)
        {
            for (int i = 0; i < shrines.Length; i++) if (shrines[i] != null && shrines[i].interactableId == id) return true;
            for (int i = 0; i < collects.Length; i++) if (collects[i] != null && collects[i].interactableId == id) return true;
            for (int i = 0; i < mechs.Length; i++) if (mechs[i] != null && mechs[i].interactableId == id) return true;
            for (int i = 0; i < inspects.Length; i++) if (inspects[i] != null && inspects[i].interactableId == id) return true;
            for (int i = 0; i < hittables.Length; i++) if (hittables[i] != null && hittables[i].interactableId == id) return true;
            return false;
        }

        static void LogReport(SceneBindReport r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"[NineHeavenSceneBinder] 场景锚点诊断：发现 {r.totalSceneAnchors} 个 WorldAnchor | 本次自动装配 NPC:{r.boundNpcs} 交互物:{r.boundInteractables} 秘境/终局Boss:{r.boundMonsters} | 已存在跳过:{r.skippedExisting} | 待主脑补锚点:{r.missingAnchors.Count}");
            int preview = Mathf.Min(12, r.missingAnchors.Count);
            for (int i = 0; i < preview; i++)
                sb.AppendLine("  · " + r.missingAnchors[i]);
            if (r.missingAnchors.Count > preview)
                sb.AppendLine($"  · ……其余 {r.missingAnchors.Count - preview} 项缺锚点待主脑陆续放置");
            Debug.Log(sb.ToString());
        }
    }
}
