using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Talisman;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 九重天 V4 23套实景写实模型零冲突运行时装配桥（NineHeavenV4VisualBridge）：
    /// - 绝不修改任何 .unity 场景或会话 B 已有脚本，通过 AfterSceneLoad 自动生效；
    /// - P0 根治防穿地：自动为所有地面 MythEnemyBase 补齐 CharacterController 并回填 cc 字段，彻底杜绝追击 9.8m/s 掉穿地板；
    /// - P1 打击同步与生态闭环：自动为巡逻怪补挂 MonsterEcologyAgent，按 Windup/Strike/Recover 同步动画速度与命中帧，接通石傀 WakeUp、土蝼 WarningPaw、毕方 BeakThrust/FissureCast、夔影 LightningCast；
    /// - P2 活态表现：NPC 差异化色调、元素石傀符文微光、7 套交互器物呼吸/旋转活态特效、死亡金墨渐隐退场。
    /// </summary>
    public sealed class NineHeavenV4VisualBridge : MonoBehaviour
    {
        const string ResRoot = "NineHeavenV4/";
        static NineHeavenV4VisualBridge instance;
        static readonly FieldInfo EnemyCcField = typeof(MythEnemyBase).GetField("cc", BindingFlags.Instance | BindingFlags.NonPublic);

        float nextScanAt;
        bool roadPatrolsEnsured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAttachToScene(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToScene(scene);
        }

        static void TryAttachToScene(Scene scene)
        {
            if (!scene.IsValid()) return;
            bool isNineHeaven = scene.name.IndexOf("NineHeaven", StringComparison.OrdinalIgnoreCase) >= 0
                || scene.name.IndexOf("Tier", StringComparison.OrdinalIgnoreCase) >= 0
                || scene.name.IndexOf("FirstHeaven", StringComparison.OrdinalIgnoreCase) >= 0
                || UnityEngine.Object.FindObjectOfType<NineHeavenSceneBinder>() != null
                || UnityEngine.Object.FindObjectOfType<TravelController>() != null;
            if (!isNineHeaven) return;

            if (instance == null)
            {
                var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
                instance = host.GetComponent<NineHeavenV4VisualBridge>() ?? host.AddComponent<NineHeavenV4VisualBridge>();
            }
            instance.roadPatrolsEnsured = false;
            instance.nextScanAt = Time.time + 0.15f;
        }

        void Update()
        {
            if (Time.time < nextScanAt) return;
            nextScanAt = Time.time + 0.65f;
            ScanAndUpgradeAll();
        }

        public void ScanAndUpgradeAll()
        {
            if (!roadPatrolsEnsured)
            {
                roadPatrolsEnsured = true;
                EnsureRoadPatrolsAtAnchors();
            }

            // 1. 升级所有 MythEnemyBase（补齐 CharacterController 防穿地 + 替换写实 V4 角色 + 元素符文自发光）
            var enemies = FindObjectsOfType<MythEnemyBase>(true);
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.transform.Find("V4_VisualRoot") != null) continue;
                string charId = ResolveMonsterCharId(e.monsterId, out float targetH, out Color tint, out Color emission);
                if (string.IsNullOrEmpty(charId)) continue;
                bool isFlying = (e is QinyuanFlyingAI) || charId == "06_Qinyuan";
                if (!isFlying)
                    EnsureGroundedCharacterController(e, targetH);
                AttachCharacterVisual(e.gameObject, charId, targetH, tint, emission, isNpc: false, enemyAi: e, npcInt: null, npcAgent: null);
            }

            // 2. 升级所有 NpcInteractable（全部 10 位九重天 NPC，含差异化色调与 UnscaledTime 对话拱手）
            var npcs = FindObjectsOfType<NpcInteractable>(true);
            for (int i = 0; i < npcs.Length; i++)
            {
                var n = npcs[i];
                if (n == null || n.transform.Find("V4_VisualRoot") != null) continue;
                string charId = ResolveNpcCharId(n.ResolvedNpcId, out float targetH, out Color tint, out Color emission);
                if (string.IsNullOrEmpty(charId)) continue;
                var agent = n.GetComponent<NpcAutonomousAgent>();
                AttachCharacterVisual(n.gameObject, charId, targetH, tint, emission, isNpc: true, enemyAi: null, npcInt: n, npcAgent: agent);
            }

            // 3. 兼容升级旧版 TravelEnemyAI（替换旧胶囊体 / 乌鸦 / 老鹰占位）
            var legacyEnemies = FindObjectsOfType<TravelEnemyAI>(true);
            for (int i = 0; i < legacyEnemies.Length; i++)
            {
                var le = legacyEnemies[i];
                if (le == null || le.transform.Find("V4_VisualRoot") != null) continue;
                string n = le.gameObject.name.ToLowerInvariant();
                string cid = (n.Contains("boss") || n.Contains("金乌")) ? "07_Bifang"
                    : (n.Contains("鸦") || n.Contains("crow") || n.Contains("eagle") ? "06_Qinyuan" : "02_StoneConstruct");
                float h = cid == "07_Bifang" ? 3.0f : (cid == "06_Qinyuan" ? 1.35f : 2.0f);
                AttachCharacterVisual(le.gameObject, cid, h, Color.white, Color.black, isNpc: false, enemyAi: null, npcInt: null, npcAgent: null);
            }

            // 4. 为尚无实体模型的交互锚点自动装配 7 套核心写实器物，并挂载活态微动/微光组件
            UpgradeInteractablesOfType<ShrineWaypointInteractable>(c => "P01_XingguanYuntai", 2.4f);
            UpgradeInteractablesOfType<InspectableInteractable>(c => ResolveInspectableProp(c.interactableId), 2.8f);
            UpgradeInteractablesOfType<MechanismInteractable>(c => ResolveMechanismProp(c.interactableId, c.subType), 2.5f);
            UpgradeInteractablesOfType<CollectibleInteractable>(c => ResolveCollectibleProp(c.interactableId), 0.95f);

            // 5. 零改 TalismanController.cs 自动热插拔 3D 博物馆级【宣花聚灵葫芦】Prefab！
            EnsureTalismanGourdPrefabBound();
        }

        static GameObject cachedGourdTalismanPrefab;

        static void EnsureTalismanGourdPrefabBound()
        {
            var tc = TalismanController.Instance ?? FindObjectOfType<TalismanController>(true);
            if (tc == null || tc.customGourdVfxPrefab != null) return;
            if (cachedGourdTalismanPrefab == null)
                cachedGourdTalismanPrefab = Resources.Load<GameObject>(ResRoot + "Props/Talisman_XuanhuaGourd");
            if (cachedGourdTalismanPrefab != null)
                tc.customGourdVfxPrefab = cachedGourdTalismanPrefab;
        }

        /// <summary>
        /// P0 核心根治：GuardianMeleeAI / BifangEmberAI / KuiThunderAI 均依赖 MythEnemyBase.cc（CharacterController）做重力与地面碰撞，
        /// 缺失时 MovePlanar 会直接 transform.position += Vector3.down * 9.8f * dt 导致追击瞬间穿地掉进虚空！
        /// 这里零侵入为所有地面怪补齐精确尺寸的 CharacterController 并通过反射写入基类 cc 引用。
        /// </summary>
        static void EnsureGroundedCharacterController(MythEnemyBase enemy, float targetHeight)
        {
            if (enemy == null) return;
            GameObject go = enemy.gameObject;

            // 先确保立足点落在真实石阶表面上（避开屋顶/自身碰撞体）
            Vector3 p = go.transform.position;
            if (TrySampleGroundBelow(p, go.transform, out float groundY) && Mathf.Abs(p.y - groundY) < 2.2f)
            {
                p.y = groundY + 0.02f;
                go.transform.position = p;
            }

            // 停用旧的 CapsuleCollider，避免与 CharacterController 重叠卡死
            foreach (var cap in go.GetComponents<CapsuleCollider>())
                if (cap != null && !cap.isTrigger) cap.enabled = false;

            var cc = go.GetComponent<CharacterController>();
            if (cc == null) cc = go.AddComponent<CharacterController>();

            Vector3 ls = go.transform.lossyScale;
            float sy = Mathf.Max(Mathf.Abs(ls.y), 0.01f);
            float sxz = Mathf.Max((Mathf.Abs(ls.x) + Mathf.Abs(ls.z)) * 0.5f, 0.01f);
            float hLocal = Mathf.Clamp(targetHeight, 1.4f, 4.9f) / sy;
            float rLocal = Mathf.Clamp(targetHeight * 0.24f, 0.42f, 1.15f) / sxz;

            cc.height = Mathf.Max(hLocal, rLocal * 2.05f);
            cc.radius = rLocal;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.stepOffset = Mathf.Min(0.55f / sy, cc.height * 0.30f);
            cc.slopeLimit = 54f;
            cc.skinWidth = Mathf.Clamp(0.06f / sy, 0.02f, 0.12f);
            cc.enabled = true;

            if (EnemyCcField != null)
                EnemyCcField.SetValue(enemy, cc);
        }

        internal static bool TrySampleGroundBelow(Vector3 pos, Transform ignoreRoot, out float groundY)
        {
            return TrySampleGroundWithNormal(pos, ignoreRoot, out groundY, out _);
        }

        internal static bool TrySampleGroundWithNormal(Vector3 pos, Transform ignoreRoot, out float groundY, out Vector3 groundNormal)
        {
            groundY = pos.y;
            groundNormal = Vector3.up;
            var hits = Physics.RaycastAll(pos + Vector3.up * 1.45f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                var tr = hits[i].transform;
                if (tr == null) continue;
                if (ignoreRoot != null && (tr == ignoreRoot || tr.IsChildOf(ignoreRoot))) continue;
                if (tr.GetComponentInParent<MythEnemyBase>() != null ||
                    tr.GetComponentInParent<TravelController>() != null ||
                    tr.GetComponentInParent<NpcInteractable>() != null)
                    continue;
                if (hits[i].point.y > best)
                {
                    best = hits[i].point.y;
                    groundNormal = hits[i].normal.sqrMagnitude > 0.01f ? hits[i].normal.normalized : Vector3.up;
                    found = true;
                }
            }
            if (found) groundY = best;
            return found;
        }

        void EnsureRoadPatrolsAtAnchors()
        {
            var anchors = FindObjectsOfType<WorldAnchor>(true);
            if (anchors == null || anchors.Length == 0) return;
            var byId = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < anchors.Length; i++)
                if (anchors[i] != null && !string.IsNullOrEmpty(anchors[i].anchorId))
                    byId[anchors[i].anchorId] = anchors[i];

            // 按九重天 T1–T9 梯度自动落位真实巡逻怪与 Boss（全部挂齐 MonsterEcologyAgent 活体生态！）
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T1_A04_FirstSkyGate", "MON_STONE_CONSTRUCT", new Vector3(1.8f, 0f, 3.2f));
            TrySpawnPatrolAt<QinyuanFlyingAI>(byId, "T1_A05_CloudPineTerrace", "MON_QINYUAN", new Vector3(-2.5f, 3.5f, 2.0f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T2_A01_EntryPlaza", "MON_STONE_CONSTRUCT", new Vector3(-1.6f, 0f, 3.0f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T2_A06_CliffGate", "MON_STONE_CONSTRUCT", new Vector3(0f, 0f, 2.8f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T4_A03_BeaconPlinth", "MON_FLAME_CONSTRUCT", new Vector3(1.5f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T5_A04_SnowPineCliff", "MON_FROST_CONSTRUCT", new Vector3(1.5f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T6_A04_TwinPillars", "MON_THUNDER_CONSTRUCT", new Vector3(1.5f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "Z7_A02_MoonScreen", "MON_CELESTIAL_GUARD", new Vector3(0f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T7_A02_MainBridge", "MON_CELESTIAL_GUARD", new Vector3(0f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T8_A02_OctagonHubP03", "MON_CELESTIAL_ELITE", new Vector3(0f, 0f, 2.5f));
            TrySpawnPatrolAt<GuardianMeleeAI>(byId, "T8_A02_CorridorMid", "MON_CELESTIAL_GUARD", new Vector3(0f, 0f, 2.5f));

            bool hasJulingshenBoss = FindObjectOfType<JulingshenBossAI>(true) != null;
            if (!hasJulingshenBoss)
                TrySpawnPatrolAt<JulingshenBossAI>(byId, "T9_A03_TwinQueArena", "MON_JULINGSHEN_BOSS", Vector3.zero);
        }

        void TrySpawnPatrolAt<T>(Dictionary<string, WorldAnchor> byId, string anchorId, string monsterId, Vector3 localOffset) where T : MythEnemyBase
        {
            if (!byId.TryGetValue(anchorId, out var anchor)) return;
            string childName = $"[V4_Patrol] {monsterId}@{anchorId}";
            if (anchor.transform.Find(childName) != null) return;

            var go = new GameObject(childName);
            go.SetActive(false);
            go.transform.SetParent(anchor.transform, false);
            Vector3 worldPos = anchor.transform.TransformPoint(localOffset);
            if (typeof(T) != typeof(QinyuanFlyingAI) && TrySampleGroundBelow(worldPos, go.transform, out float gy))
                worldPos.y = gy + 0.02f;
            go.transform.position = worldPos;

            var ai = go.AddComponent<T>();
            ai.monsterId = monsterId;

            // 为路边守卫补齐活体生态组件（石傀休眠苏醒、天兵结伴巡逻冒泡、敲钟/筋斗云反应！）
            var eco = go.AddComponent<MonsterEcologyAgent>();
            eco.overrideMonsterId = monsterId;

            if (typeof(T) == typeof(QinyuanFlyingAI))
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.height = 1.4f;
                cap.radius = 0.55f;
                cap.center = new Vector3(0f, 0.7f, 0f);
            }
            go.SetActive(true);
        }

        void UpgradeInteractablesOfType<T>(Func<T, string> propResolver, float defaultH) where T : MonoBehaviour
        {
            var list = FindObjectsOfType<T>(true);
            for (int i = 0; i < list.Length; i++)
            {
                var c = list[i];
                if (c == null || c.transform.Find("V4_VisualRoot") != null) continue;
                if (HasNonPrimitiveRenderer(c.gameObject)) continue;

                string propId = propResolver(c);
                if (string.IsNullOrEmpty(propId)) continue;
                var prefab = Resources.Load<GameObject>(ResRoot + "Props/" + propId);
                if (prefab == null) continue;

                DisablePlaceholderRenderers(c.gameObject);
                var vis = Instantiate(prefab, c.transform);
                vis.name = "V4_VisualRoot";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.identity;
                SnapVisualFeetToParentZero(vis);

                // 为 7 套器物挂载活态演出组件（浑天仪自转、玉简悬浮、云台/导雷桩/炼丹炉灵光呼吸）
                var fx = vis.GetComponent<NineHeavenV4PropFx>() ?? vis.AddComponent<NineHeavenV4PropFx>();
                fx.Init(propId);

                if (c.GetComponentInChildren<Collider>() == null)
                {
                    var bc = c.gameObject.AddComponent<BoxCollider>();
                    bc.center = Vector3.up * (defaultH * 0.5f);
                    bc.size = new Vector3(1.2f, defaultH, 1.2f);
                }
            }
        }

        static void AttachCharacterVisual(
            GameObject host, string charId, float targetHeight, Color tint, Color emission,
            bool isNpc, MythEnemyBase enemyAi, NpcInteractable npcInt, NpcAutonomousAgent npcAgent)
        {
            var prefab = Resources.Load<GameObject>(ResRoot + "Characters/" + charId);
            if (prefab == null) return;

            DisablePlaceholderRenderers(host);
            var vis = Instantiate(prefab, host.transform);
            vis.name = "V4_VisualRoot";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;

            // 1) 抵消父节点非均匀缩放，保证写实角色 1:1 比例绝不拉扁拉长
            Vector3 parentLossy = host.transform.lossyScale;
            vis.transform.localScale = new Vector3(
                Mathf.Abs(parentLossy.x) > 1e-4f ? 1f / parentLossy.x : 1f,
                Mathf.Abs(parentLossy.y) > 1e-4f ? 1f / parentLossy.y : 1f,
                Mathf.Abs(parentLossy.z) > 1e-4f ? 1f / parentLossy.z : 1f);

            // 2) 按纯主体网格精准缩放到真实物理身高，先采样默认动作帧再严丝合缝贴齐地面/碰撞体底面（消除石傀休眠/土蝼首帧微浮！）
            var bodyRends = GetBodyRenderers(vis);
            if (bodyRends.Count > 0 && targetHeight > 0.2f)
            {
                foreach (var r in bodyRends)
                    if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                Bounds b = bodyRends[0].bounds;
                for (int i = 1; i < bodyRends.Count; i++) b.Encapsulate(bodyRends[i].bounds);
                if (b.size.y > 0.05f && Mathf.Abs(b.size.y - targetHeight) > 0.04f)
                    vis.transform.localScale *= (targetHeight / b.size.y);
            }
            var preAnim = vis.GetComponentInChildren<Animator>(true);
            if (preAnim != null && preAnim.runtimeAnimatorController != null)
                preAnim.Update(0f);
            bool isFlying = charId == "06_Qinyuan";
            SnapVisualFeetToHostGround(vis, host, isFlying);

            // 3) 应用差异化色调与元素符文自发光（URP Lit _BaseColor + _EmissionColor）
            // 第五夜升级：4 位次要 NPC 彻底废除廉价整身荧光蓝/荧光绿染色！改为只替换 Slot 0 躯干衣袍的专属唐宋风化 PBR 材质，
            // 100% 保留自然东亚真人肤色与 3A 活眼/发卡！
            string secBodyMatRes = isNpc ? ResolveSecondaryNpcBodyMaterialRes(npcInt != null ? npcInt.ResolvedNpcId : null) : null;
            Material secBodyMat = !string.IsNullOrEmpty(secBodyMatRes) ? Resources.Load<Material>(secBodyMatRes) : null;
            if (secBodyMat != null)
            {
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_FeatherCards", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    var mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0 && (mats[0] == null || mats[0].name.IndexOf("Head4K", StringComparison.OrdinalIgnoreCase) < 0))
                    {
                        mats[0] = secBodyMat;
                        r.sharedMaterials = mats;
                    }
                }
            }

            bool hasTint = tint != Color.white;
            bool hasEmis = emission.maxColorComponent > 0.01f;
            if (hasTint || hasEmis)
            {
                foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // 保护活眼角膜高光、口腔内壁与怒吼獠牙不被角色阵营色调/元素发光覆盖！
                    if (r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        r.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    var mats = r.materials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null) continue;
                        // 保护 4K 独立真人头部材质槽（Head4K）：仅给衣袍染色，绝不把真人脸染蓝染绿或发光！
                        if (isNpc && mats[m].name.IndexOf("Head4K", StringComparison.OrdinalIgnoreCase) >= 0)
                            continue;
                        if (hasTint)
                        {
                            if (mats[m].HasProperty("_BaseColor"))
                                mats[m].SetColor("_BaseColor", mats[m].GetColor("_BaseColor") * tint);
                            else if (mats[m].HasProperty("_Color"))
                                mats[m].SetColor("_Color", mats[m].GetColor("_Color") * tint);
                        }
                        if (hasEmis && mats[m].HasProperty("_EmissionColor"))
                        {
                            mats[m].SetColor("_EmissionColor", emission);
                            mats[m].EnableKeyword("_EMISSION");
                        }
                    }
                }
            }

            // 4) 方案 2：为核心角色自动挂载真实二级弹簧骨飘带 / 盔缨 / 凤尾翎（联动九重天山风 + 挥击惯性！）
            float resolvedH = targetHeight > 0.2f ? targetHeight : 1.85f;
            if (charId == "01_Julingshen" || charId == "03_CelestialGuard" || charId == "04_Xuanheng" || charId == "11_Yunxiu" || charId == "07_Bifang")
            {
                var sc = vis.GetComponent<NineHeavenV4SpringCloth>() ?? vis.AddComponent<NineHeavenV4SpringCloth>();
                sc.ConfigureForCharacter(charId, vis.transform, resolvedH);
            }

            // 4B) 全员 10 位九重天 NPC 专属唐宋 2K PBR 3D 器物骨骼装配 + 专属神态微动作（告别 5 套皮复用！）
            if (isNpc && npcInt != null)
            {
                var npcProps = host.GetComponent<NineHeavenV4NpcProps>() ?? host.AddComponent<NineHeavenV4NpcProps>();
                npcProps.ConfigureForNpc(npcInt.ResolvedNpcId, vis.transform);
            }

            // 5) 3A 战斗演出：为持械 Boss / 守卫绑定真实刃口刀光拖尾 + 蓄力刃光 + 破招断斧碎溅
            NineHeavenV4WeaponTrail weaponTrail = null;
            Transform rightCombatWeapon = FindMountedCombatWeapon(vis.transform);
            if (rightCombatWeapon != null)
            {
                weaponTrail = vis.GetComponent<NineHeavenV4WeaponTrail>() ?? vis.AddComponent<NineHeavenV4WeaponTrail>();
                weaponTrail.ConfigureForWeapon(rightCombatWeapon, charId, resolvedH);
            }

            // 6) 3A 实时生命感与地形耦合 + 动画关键帧音效/顿帧/气场粒子
            var anim = vis.GetComponentInChildren<Animator>(true);
            NineHeavenV4AnimDriver drv = null;
            if (anim != null)
                drv = host.GetComponent<NineHeavenV4AnimDriver>() ?? host.AddComponent<NineHeavenV4AnimDriver>();

            var livingIk = host.GetComponent<NineHeavenV4LivingIK>() ?? host.AddComponent<NineHeavenV4LivingIK>();
            livingIk.Configure(vis.transform, charId, resolvedH, isNpc, isFlying, enemyAi, drv, emission, rightCombatWeapon);

            var audioAura = host.GetComponent<NineHeavenV4AudioAndAura>() ?? host.AddComponent<NineHeavenV4AudioAndAura>();
            audioAura.Configure(anim, vis.transform, charId, resolvedH, isNpc, enemyAi);

            NineHeavenV4BossDrama bossDrama = null;
            if (!isNpc && enemyAi != null && (charId == "01_Julingshen" || charId == "07_Bifang" || charId == "08_Kui"))
            {
                bossDrama = host.GetComponent<NineHeavenV4BossDrama>() ?? host.AddComponent<NineHeavenV4BossDrama>();
                bossDrama.Configure(charId, enemyAi);
            }

            if (anim != null)
            {
                var eco = host.GetComponent<MonsterEcologyAgent>();
                var facialLife = host.GetComponent<NineHeavenV4FacialLife>() ?? host.AddComponent<NineHeavenV4FacialLife>();
                facialLife.Configure(vis.transform, charId, isNpc, enemyAi, npcInt, drv);
                if (drv != null)
                    drv.Bind(anim, vis.transform, charId, isNpc, isFlying, enemyAi, eco, npcInt, npcAgent, weaponTrail, livingIk, audioAura, bossDrama, resolvedH, facialLife);
            }
        }

        static Transform FindMountedCombatWeapon(Transform root)
        {
            if (root == null) return null;
            if (root.name.StartsWith("Mounted_W01", StringComparison.Ordinal) ||
                root.name.StartsWith("Mounted_W02", StringComparison.Ordinal) ||
                root.name.StartsWith("Mounted_W03", StringComparison.Ordinal))
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindMountedCombatWeapon(root.GetChild(i));
                if (f != null) return f;
            }
            return null;
        }

        static void SnapVisualFeetToHostGround(GameObject vis, GameObject host, bool isFlying)
        {
            var rends = GetBodyRenderers(vis);
            if (rends.Count == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Count; i++) b.Encapsulate(rends[i].bounds);

            float targetFootY = host.transform.position.y;
            if (!isFlying)
            {
                var cc = host.GetComponent<CharacterController>();
                if (cc != null && cc.enabled)
                {
                    targetFootY = cc.bounds.min.y;
                }
                else
                {
                    var col = host.GetComponent<Collider>();
                    if (col != null && col.enabled && col.bounds.size.y > 0.1f)
                        targetFootY = col.bounds.min.y;
                }
                // 真实地表精校（消除 NPC/地面怪因胶囊偏置导致的 3~15cm 离地浮空或半截脚陷地！）
                if (TrySampleGroundBelow(host.transform.position, host.transform, out float terrainY) &&
                    Mathf.Abs(terrainY - targetFootY) < 0.85f)
                {
                    targetFootY = terrainY;
                }
            }
            float lift = targetFootY - b.min.y;
            vis.transform.position += Vector3.up * lift;
        }

        static List<Renderer> GetBodyRenderers(GameObject vis)
        {
            var skinned = new List<Renderer>();
            var fallback = new List<Renderer>();
            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || IsUnderMountedWeapon(r.transform, vis.transform)) continue;
                if (r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_FeatherCards", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                if (r is SkinnedMeshRenderer) skinned.Add(r);
                fallback.Add(r);
            }
            return skinned.Count > 0 ? skinned : fallback;
        }

        static bool IsUnderMountedWeapon(Transform t, Transform stopAt)
        {
            while (t != null && t != stopAt)
            {
                if (t.name.StartsWith("Mounted_", StringComparison.Ordinal) ||
                    t.name.StartsWith("MountedNpcProp_", StringComparison.Ordinal)) return true;
                t = t.parent;
            }
            return false;
        }

        static void SnapVisualFeetToParentZero(GameObject vis)
        {
            var rends = GetBodyRenderers(vis);
            if (rends.Count == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Count; i++) b.Encapsulate(rends[i].bounds);
            float parentY = vis.transform.parent != null ? vis.transform.parent.position.y : 0f;
            vis.transform.position += Vector3.up * (parentY - b.min.y);
        }

        static bool HasNonPrimitiveRenderer(GameObject go)
        {
            var rends = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                var mf = rends[i].GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string mn = mf.sharedMesh.name;
                if (mn != "Capsule" && mn != "Cube" && mn != "Sphere" && mn != "Cylinder")
                    return true;
            }
            return go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
        }

        static void DisablePlaceholderRenderers(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r is ParticleSystemRenderer) continue;
                if (r.name.IndexOf("Vfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("Vortex", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                r.enabled = false;
            }
        }

        static string ResolveMonsterCharId(string monsterId, out float height, out Color tint, out Color emission)
        {
            height = 2.0f; tint = Color.white; emission = Color.black;
            if (string.IsNullOrEmpty(monsterId)) return null;
            switch (monsterId)
            {
                case "MON_JULINGSHEN_BOSS":   height = 4.80f; return "01_Julingshen";
                case "MON_STONE_CONSTRUCT":   height = 2.05f; return "02_StoneConstruct";
                case "MON_FLAME_CONSTRUCT":   height = 2.15f; tint = new Color(1.18f, 0.76f, 0.62f, 1f); emission = new Color(0.32f, 0.10f, 0.02f); return "02_StoneConstruct";
                case "MON_FROST_CONSTRUCT":   height = 2.15f; tint = new Color(0.74f, 0.96f, 1.18f, 1f); emission = new Color(0.05f, 0.22f, 0.34f); return "02_StoneConstruct";
                case "MON_THUNDER_CONSTRUCT": height = 2.20f; tint = new Color(0.86f, 0.78f, 1.18f, 1f); emission = new Color(0.16f, 0.12f, 0.34f); return "02_StoneConstruct";
                case "MON_CELESTIAL_GUARD":   height = 1.95f; return "03_CelestialGuard";
                case "MON_CELESTIAL_ELITE":   height = 2.15f; tint = new Color(1.16f, 1.04f, 0.78f, 1f); emission = new Color(0.20f, 0.15f, 0.03f); return "03_CelestialGuard";
                case "MON_TULOU":             height = 1.85f; return "05_Tulou";
                case "MON_TULOU_ALPHA":       height = 2.50f; return "05_Tulou";
                case "MON_QINYUAN":           height = 1.25f; return "06_Qinyuan";
                case "MON_QINYUAN_MATRIARCH": height = 1.75f; tint = new Color(1.12f, 0.88f, 1.14f, 1f); return "06_Qinyuan";
                case "MON_BIFANG_WARDEN":     height = 3.20f; emission = new Color(0.16f, 0.05f, 0.01f); return "07_Bifang";
                case "MON_KUI_THUNDER":       height = 3.80f; emission = new Color(0.04f, 0.11f, 0.18f); return "08_Kui";
                default:                      height = 2.00f; return "02_StoneConstruct";
            }
        }

        static string ResolveSecondaryNpcBodyMaterialRes(string npcId)
        {
            // 第六夜升级：4 位次要 NPC 均已拥有 100% 独立 4K 头雕 + 专属风化唐宋布袍 Prefab（13..16），不再运行期覆盖 Slot 0 材质！
            return null;
        }

        static string ResolveNpcCharId(string npcId, out float height, out Color tint, out Color emission)
        {
            height = 1.82f; tint = Color.white; emission = Color.black;
            if (string.IsNullOrEmpty(npcId)) return "04_Xuanheng";
            switch (npcId)
            {
                case "npc_t1_warden":         height = 1.88f; return "04_Xuanheng";
                case "npc_t2_herb_boy":       height = 1.48f; return "09_Qingnang";
                case "npc_t4_smith":          height = 1.82f; return "10_Chiye";
                // 第六夜终极去撞脸：4 位次要 NPC 全部拥有独立 4K 雕脸 + 3D 活眼分唇开口 + 专属发须与风化布袍 Prefab（9/9 一人一貌零撞脸！）
                case "npc_t5_frost_wanderer": height = 1.80f; return "15_FrostWanderer";
                case "npc_t6_thunder_sage":   height = 1.86f; return "14_ThunderSage";
                case "npc_z7_jade_keeper":    height = 1.66f; return "11_Yunxiu";
                case "npc_t8_chronicler":     height = 1.84f; return "12_Mochen";
                case "npc_z3_jianmu_elder":   height = 1.80f; return "13_JianmuElder";
                case "npc_t9_julingshen":     height = 4.80f; return "01_Julingshen";
                case "npc_t9_taibai_envoy":   height = 1.88f; return "16_TaibaiEnvoy";
                default:                      height = 1.84f; return "04_Xuanheng";
            }
        }

        static string ResolveInspectableProp(string id)
        {
            if (string.IsNullOrEmpty(id)) return "P02_StarStele";
            string u = id.ToUpperInvariant();
            if (u.Contains("WT_") || u.Contains("WATCH") || u.Contains("WANGYUN") || u.Contains("ARMILLARY") || u.Contains("OVERLOOK"))
                return "P03_ArmillaryInstrument";
            if (u.Contains("FURNACE") || u.Contains("ALCHEMY"))
                return "P05_AlchemyFurnace";
            return "P02_StarStele";
        }

        static string ResolveMechanismProp(string id, string subType)
        {
            string s = ((id ?? "") + "_" + (subType ?? "")).ToUpperInvariant();
            if (s.Contains("THUNDER") || s.Contains("LIGHTNING") || s.Contains("BAGUA")) return "P04_LightningPillar";
            if (s.Contains("ALCHEMY") || s.Contains("FURNACE") || s.Contains("CENSER")) return "P05_AlchemyFurnace";
            return "P04_LightningPillar";
        }

        static string ResolveCollectibleProp(string id)
        {
            string u = (id ?? "").ToUpperInvariant();
            if (u.Contains("PAGE") || u.Contains("BOOK") || u.Contains("SCROLL") || u.Contains("SLIP"))
                return "P06_SkyBookSlip";
            return "P07_KunlunChest";
        }
    }
}
