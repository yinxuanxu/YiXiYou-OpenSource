using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.Talisman;

namespace Zaomeng
{
    /// <summary>
    /// 正式包 & 编辑器通用 F7 纯净验收直通车（默认 100% 隐身零干扰，绝不修改任何 .unity 场景）：
    /// - 不按 F7 时与正式发售体验完全一致；按 F7 唤出双栏验收台并释放鼠标；
    /// - 一键满配验收号：全 6 主招 + 全 5 奇术（含筋斗云）+ 全 3 法宝 + 5 套披挂 + 9 卷天书 + 9 重星官云台全亮 + 9999 灵蕴；
    /// - 支持跨幕直跳（第一幕地府 / 第二幕昆仑一至二重 / 第三幕昆仑三至九重）以及一键空降 T5 寒峰雪崖 / T9 巨灵神双阙；
    /// - 内置无敌回满血蓝开关与一键重置回纯净开荒档。
    /// </summary>
    public sealed class NineHeavenDevSandbox : MonoBehaviour
    {
        const string ModalId = "NineHeavenDevSandbox";
        const string PrefFullAccess = "zm_qa_full_access";
        const string PrefGodMode = "zm_qa_god_mode";

        public KeyCode toggleKey = KeyCode.F7;

        public static NineHeavenDevSandbox Instance { get; private set; }
        public static bool PlaytestFullAccessEnabled { get; private set; }
        public static bool GodModeEnabled { get; private set; }
        public bool IsActive { get; private set; }

        readonly List<GameObject> spawnedRealProps = new List<GameObject>();
        float pendingParryTestAt = -1f;
        int previewCutsceneCursor;
        Damageable cachedPlayerHealth;
        ManaPool cachedPlayerMana;
        float nextPlayerResolveAt;

        // 工程内真实高模 3D 预制体路径（仅在 Editor 下按需加载，零胶囊方块）
        const string PrefabStoneLion = "Assets/_Game/Models/Realms/NineHeavenKit/StoneLion/StoneLion_NineHeaven.prefab";
        const string PrefabEagleEnemy = "Assets/_Game/Models/Enemies/eagle_rigged.fbx";
        const string PrefabCrowEnemy = "Assets/_Game/Models/Enemies/crow_rigged.fbx";
        const string PrefabRitualCenser = "Assets/_Game/Models/Realms/NineHeavenKit/Tier3/T3_RitualCenser/T3_RitualCenser.prefab";
        const string PrefabMossStele = "Assets/_Game/Models/Realms/NineHeavenKit/Tier2/T2_MossStele/T2_MossStele.prefab";
        const string PrefabThunderStake = "Assets/_Game/Models/Realms/NineHeavenKit/CodexHardSurfacePack/Prefabs/T6_CDX_ThunderStake.prefab";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            PlaytestFullAccessEnabled = PlayerPrefs.GetInt(PrefFullAccess, 0) == 1;
            GodModeEnabled = PlayerPrefs.GetInt(PrefGodMode, 0) == 1;
        }

        void Awake()
        {
            Instance = this;
            PlaytestFullAccessEnabled = PlayerPrefs.GetInt(PrefFullAccess, 0) == 1;
            GodModeEnabled = PlayerPrefs.GetInt(PrefGodMode, 0) == 1;
            InkGoldUI.RegisterModal(ModalId, () => IsActive, () => false, ClosePanelOnly, escPriority: 96);
        }

        void OnDestroy()
        {
            InkGoldUI.UnregisterModal(ModalId);
            if (Instance == this) Instance = null;
            DestroySandbox();
        }

        void ClosePanelOnly()
        {
            if (!IsActive) return;
            IsActive = false;
            InkGoldUI.NotifyModalClosed(0.10f);
        }

        void Update()
        {
            if (!MainMenu.IsOpen && Input.GetKeyDown(toggleKey))
            {
                if (IsActive) ClosePanelOnly();
                else if (!InkGoldUI.IsAnyModalOpen) SpawnSandboxInFrontOfPlayer();
            }

            if (GodModeEnabled)
            {
                if (cachedPlayerHealth == null && Time.unscaledTime >= nextPlayerResolveAt)
                {
                    nextPlayerResolveAt = Time.unscaledTime + 0.6f;
                    var p = FindPlayer();
                    if (p != null)
                    {
                        cachedPlayerHealth = p.GetComponent<Damageable>();
                        cachedPlayerMana = p.GetComponent<ManaPool>();
                    }
                }
                if (cachedPlayerHealth != null && cachedPlayerHealth.IsAlive)
                {
                    cachedPlayerHealth.invulnerable = true;
                    if (cachedPlayerHealth.HealthPercent < 0.99f)
                        cachedPlayerHealth.Heal(cachedPlayerHealth.maxHealth);
                }
                if (cachedPlayerMana != null && cachedPlayerMana.Current < cachedPlayerMana.maxMana * 0.95f)
                    cachedPlayerMana.Restore(cachedPlayerMana.maxMana);
            }

            // 模拟来袭重击（方便玩家空地实测 [T] 铜头铁臂完美弹反火花、碎石与顿帧）
            if (pendingParryTestAt > 0f && Time.time >= pendingParryTestAt)
            {
                pendingParryTestAt = -1f;
                var player = FindPlayer();
                if (player != null)
                {
                    var dmg = player.GetComponent<Damageable>();
                    if (dmg != null && dmg.IsAlive)
                    {
                        bool prevInv = dmg.invulnerable;
                        dmg.invulnerable = false;
                        var info = new DamageInfo
                        {
                            amount = 18f,
                            hitPoint = player.position + Vector3.up * 1.15f + player.forward * 0.45f,
                            knockback = -player.forward * 4f,
                            isDot = false
                        };
                        dmg.TakeDamage(info);
                        if (GodModeEnabled) dmg.invulnerable = prevInv;
                    }
                }
            }
        }

        public void SpawnSandboxInFrontOfPlayer()
        {
            IsActive = true;
            var player = FindPlayer();
            if (player != null)
            {
                var cloud = CloudSomersaultController.Instance ?? player.GetComponent<CloudSomersaultController>();
                if (cloud != null) cloud.allowDevFreeFlight = true;
            }
            InkGoldUI.SyncCursorState();
            Toast.Show("F7 验收直通车已开启（鼠标已释放，再按 F7 或 Esc 收起）", 2.4f);
        }

        /// <summary>一键开通满配全通验收号：全神通、全法宝、全披挂、全九重传送点亮与海量灵蕴。</summary>
        public void GrantFullPlaytestAccess()
        {
            PlaytestFullAccessEnabled = true;
            PlayerPrefs.SetInt(PrefFullAccess, 1);

            // 1. 全部 6 主招 & 5 奇术（含筋斗云）
            SkillProgress.RestoreKills(99);
            UnifiedSaveManager.UnlockAbility("immobilize");
            UnifiedSaveManager.UnlockAbility("fieryEyes");
            UnifiedSaveManager.UnlockAbility("ironBody");
            UnifiedSaveManager.UnlockAbility("safeCircle");
            UnifiedSaveManager.UnlockAbility("cloudSomersault");

            var player = FindPlayer();
            if (player != null)
            {
                var cloud = CloudSomersaultController.Instance ?? player.GetComponent<CloudSomersaultController>();
                if (cloud != null) cloud.allowDevFreeFlight = true;
            }

            // 2. 全部 3 件西游法宝 + 四秘铸材
            TalismanController.GrantAllGourdFragmentsForSandbox();
            TalismanController.Unlock(TalismanCatalog.IdGourd, true, false);
            TalismanController.Unlock(TalismanCatalog.IdThunderBell, false, false);
            TalismanController.Unlock(TalismanCatalog.IdPearlUmbrella, false, false);

            // 3. 九重天全部 9 处星官云台 & 迷雾解锁（M 键舆图任意瞬移）
            MapDataCatalog.EnsureLoaded();
            var tiers = MapDataCatalog.OrderedTiers;
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    var t = tiers[i];
                    if (t == null) continue;
                    UnifiedSaveManager.RevealFogZone(t.zoneId);
                    if (!string.IsNullOrEmpty(t.primaryWaypointId))
                        UnifiedSaveManager.UnlockWaypoint(t.primaryWaypointId);
                }
            }

            // 4. 五套披挂 + 九卷天书 + 9999 灵蕴（畅快体验 14 门金缮破墨与 3D 暗棚换装）
            int[] gearIds =
            {
                ItemDb.MakeGradedId(12, 0), ItemDb.MakeGradedId(41, 1), ItemDb.MakeGradedId(22, 0), ItemDb.MakeGradedId(61, 1),
                ItemDb.MakeGradedId(521, 1), ItemDb.MakeGradedId(522, 1), ItemDb.MakeGradedId(523, 2), ItemDb.MakeGradedId(524, 1),
                ItemDb.MakeGradedId(506, 0), ItemDb.MakeGradedId(501, 1), ItemDb.MakeGradedId(502, 1), ItemDb.MakeGradedId(503, 1),
                ItemDb.MakeGradedId(511, 2), ItemDb.MakeGradedId(512, 2), ItemDb.MakeGradedId(513, 2), ItemDb.MakeGradedId(516, 2)
            };
            for (int i = 0; i < gearIds.Length; i++)
                if (!Inventory.HasItemAnywhere(gearIds[i])) Inventory.Add(gearIds[i], 1);
            for (int id = 301; id <= 309; id++)
                if (Inventory.CountOf(id) == 0) Inventory.Add(id, 1);
            UnifiedSaveManager.SetWorldFlag("SKYBOOK_ALL_NINE", "1");
            UnifiedSaveManager.SetWorldFlag("FLAG_SKYBOOK_COMPLETE", "1");
            Progress.RefundEssenceDirect(9999);
            GourdBrewSystem.Instance?.RefillCharges(silent: true);
            PlayerPrefs.Save();
            UnifiedSaveManager.AutoSave(player);

            Sfx.UiLevelUp();
            Toast.Show("已开通【满配验收号】：全 14 神通 / 3 法宝 / 5 套披挂 / 9 重舆图直飞 / 9999 灵蕴！", 3.6f);
        }

        public void ToggleGodMode()
        {
            GodModeEnabled = !GodModeEnabled;
            PlayerPrefs.SetInt(PrefGodMode, GodModeEnabled ? 1 : 0);
            PlayerPrefs.Save();
            if (!GodModeEnabled && cachedPlayerHealth != null)
                cachedPlayerHealth.invulnerable = false;
            Sfx.UiClick();
            Toast.Show(GodModeEnabled ? "无敌测试模式已开启（满血满蓝 + 防跌落摔死）" : "无敌测试模式已关闭（恢复真实受击与跌落）", 2.2f);
        }

        public void QuickJumpToTier(int tierOrder)
        {
            if (!PlaytestFullAccessEnabled)
            {
                PlaytestFullAccessEnabled = true;
                PlayerPrefs.SetInt(PrefFullAccess, 1);
                PlayerPrefs.Save();
            }
            MapDataCatalog.EnsureLoaded();
            var tier = MapDataCatalog.GetTierByActiveOrder(Mathf.Clamp(tierOrder, 1, 9));
            if (tier == null) return;
            if (!string.IsNullOrEmpty(tier.primaryWaypointId))
                UnifiedSaveManager.UnlockWaypoint(tier.primaryWaypointId);
            UnifiedSaveManager.RevealFogZone(tier.zoneId);

            ClosePanelOnly();
            var req = new TeleportRequest
            {
                realmId = "NineHeaven",
                zoneId = tier.zoneId,
                waypointId = !string.IsNullOrEmpty(tier.primaryWaypointId) ? tier.primaryWaypointId : tier.zoneId,
                anchorId = "",
                displayName = tier.displayName,
                activeOrder = tier.activeOrder,
                legacyTierIndex = tier.ParseLegacyTierZeroBased(),
                fallbackPosition = Vector3.zero,
                hasFallbackPosition = false
            };
            TeleportService.TryTeleport(req);
        }

        public void ResetToPureFreshSave()
        {
            PlaytestFullAccessEnabled = false;
            GodModeEnabled = false;
            PlayerPrefs.SetInt(PrefFullAccess, 0);
            PlayerPrefs.SetInt(PrefGodMode, 0);
            if (cachedPlayerHealth != null) cachedPlayerHealth.invulnerable = false;
            Progress.ResetAll();
            SkillProgress.ResetAll();
            UnifiedSaveManager.ResetCurrentForNewGame(0);
            PlayerPrefs.Save();
            Sfx.UiClick();
            Toast.Show("已重置为纯净零进度开荒档（可重新体验完整开局与解锁节奏）", 2.6f);
        }

        public void DestroySandbox()
        {
            pendingParryTestAt = -1f;
            for (int i = 0; i < spawnedRealProps.Count; i++)
                if (spawnedRealProps[i] != null) Destroy(spawnedRealProps[i]);
            spawnedRealProps.Clear();

            if (IsActive)
            {
                IsActive = false;
                InkGoldUI.NotifyModalClosed(0.10f);
                Toast.Show("F7 调试台已关闭并清理临时物体", 1.8f);
            }
        }

        GameObject InstantiateRealAsset(string editorAssetPath, string fallbackResourcePath, Vector3 groundPos, float targetHeight = 0f)
        {
            GameObject prefab = null;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(editorAssetPath))
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(editorAssetPath);
#endif
            if (prefab == null && !string.IsNullOrEmpty(fallbackResourcePath))
                prefab = Resources.Load<GameObject>(fallbackResourcePath);

            if (prefab == null)
            {
                Toast.Show("未找到对应实景 3D 模型，已跳过（不再生成廉价胶囊/方块）", 2.2f);
                return null;
            }

            var go = Instantiate(prefab, groundPos, Quaternion.identity);
            if (targetHeight > 0.05f)
            {
                var rends = go.GetComponentsInChildren<Renderer>();
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    if (b.size.y > 0.05f)
                    {
                        float k = targetHeight / b.size.y;
                        go.transform.localScale *= k;
                    }
                }
            }
            // 重新贴齐地面
            var finalRends = go.GetComponentsInChildren<Renderer>();
            if (finalRends.Length > 0)
            {
                Bounds b = finalRends[0].bounds;
                for (int i = 1; i < finalRends.Length; i++) b.Encapsulate(finalRends[i].bounds);
                float lift = groundPos.y - b.min.y;
                go.transform.position += Vector3.up * lift;
            }
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 1.0f, 0f);
                cap.radius = 0.55f;
                cap.height = 2.0f;
            }
            spawnedRealProps.Add(go);
            return go;
        }

        void SpawnRealSparEnemy<T>(string assetPath, string monsterId, float height) where T : MythEnemyBase
        {
            var player = FindPlayer();
            if (player == null) return;
            Vector3 fwd = player.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 pos = GroundSnap(player.position + fwd.normalized * 9.5f);

            var go = InstantiateRealAsset(assetPath, "Alchemy/JadeFurnace", pos, height);
            if (go == null) return;
            go.SetActive(false);
            var ai = go.AddComponent<T>();
            ai.monsterId = monsterId;
            go.transform.LookAt(new Vector3(player.position.x, go.transform.position.y, player.position.z));
            go.SetActive(true);
            Toast.Show($"已召唤实模试战目标：{monsterId}", 2.0f);
        }

        void SpawnRealInteractiveSet()
        {
            var player = FindPlayer();
            if (player == null) return;
            Vector3 fwd = player.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 origin = player.position;

            var censer = InstantiateRealAsset(PrefabRitualCenser, "Alchemy/JadeFurnace", GroundSnap(origin + fwd * 5.2f + right * 2.4f), 1.4f);
            if (censer != null)
            {
                censer.SetActive(false);
                var shrine = censer.AddComponent<ShrineWaypointInteractable>();
                shrine.interactableId = "WP_NH_Z1_PINE";
                censer.SetActive(true);
            }

            var stele = InstantiateRealAsset(PrefabMossStele, null, GroundSnap(origin + fwd * 6.0f - right * 2.6f), 2.3f);
            if (stele != null)
            {
                stele.SetActive(false);
                var insp = stele.AddComponent<InspectableInteractable>();
                insp.interactableId = "LORE_NH_Z1_STELE_01";
                stele.SetActive(true);
            }

            var stake = InstantiateRealAsset(PrefabThunderStake, null, GroundSnap(origin + fwd * 8.2f + right * 3.8f), 2.1f);
            if (stake != null)
            {
                stake.SetActive(false);
                var mech = stake.AddComponent<MechanismInteractable>();
                mech.interactableId = "MECH_SANDBOX_THUNDER_PILLAR";
                mech.subType = "BaguaThunderPillar";
                mech.displayName = "雷泽导雷桩";
                mech.oneTime = false;
                stake.SetActive(true);
            }

            Toast.Show("已布置实景 3D 香炉云台 / 青苔古碑 / 导雷桩（靠近按 G 交互）", 2.4f);
        }

        static Vector3 GroundSnap(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return pos;
        }

        static Transform FindPlayer()
        {
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) return tc.transform;
            var go = GameObject.Find("Player");
            return go != null ? go.transform : null;
        }

        void OnGUI()
        {
            if (!IsActive || MainMenu.IsOpen) return;
            GUI.depth = -25;

            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float colW = 266f * s;
            float gapX = 10f * s;
            float w = colW * 2f + gapX + 28f * s;
            float h = 568f * s;
            Rect panel = new Rect(22f * s, 96f * s, w, h);

            InkGoldUI.DrawKunlunCard(panel, 0.94f, selected: false, goldAccent: true);
            InkGoldUI.DrawText(new Rect(panel.x + 12f * s, panel.y + 8f * s, w - 24f * s, 24f * s),
                "F7 正式包全游验收直通车（按 F7 / Esc 随时隐身）", InkGoldUI.ScrollFont, F(15f), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
            InkGoldUI.DrawFadeHairline(new Rect(panel.x + 14f * s, panel.y + 34f * s, w - 28f * s, 1f), InkGoldUI.GoldSoft);

            float lx = panel.x + 14f * s;
            float rx = lx + colW + gapX;
            float bh = 28f * s;
            float yTop = panel.y + 42f * s;

            // 顶部跨栏直通区：一键满配验收号 + 三幕直跳 + T5/T9 空降 + 无敌/还原
            float fullW = w - 28f * s;
            if (InkGoldUI.DrawPrepButton(new Rect(lx, yTop, fullW, bh + 4f * s),
                PlaytestFullAccessEnabled ? "★ 已开启满配验收号（再点补发 9999 灵蕴 & 全点亮）" : "★ 一键开通满配验收号（全 14 神通/3 法宝/5 套披挂/9 重直飞/9999 灵蕴）", F(12.5f)))
            {
                GrantFullPlaytestAccess();
            }
            yTop += bh + 10f * s;

            float triW = (fullW - 12f * s) / 3f;
            if (InkGoldUI.DrawPrepButton(new Rect(lx, yTop, triW, bh), "直跳第一幕 · 幽冥地府", F(12f)))
            {
                ClosePanelOnly();
                NineHeavenSceneRouter.EnsureExists().RouteToAct(CampaignActId.Act1_UnderworldPrologue, false);
            }
            if (InkGoldUI.DrawPrepButton(new Rect(lx + triW + 6f * s, yTop, triW, bh), "直跳第二幕 · 昆仑一二重", F(12f)))
            {
                ClosePanelOnly();
                NineHeavenSceneRouter.EnsureExists().RouteToAct(CampaignActId.Act2_NineHeavenLower, false);
            }
            if (InkGoldUI.DrawPrepButton(new Rect(lx + (triW + 6f * s) * 2f, yTop, triW, bh), "直跳第三幕 · 昆仑三至九重", F(12f)))
            {
                ClosePanelOnly();
                NineHeavenSceneRouter.EnsureExists().RouteToAct(CampaignActId.Act3_NineHeavenUpper, false);
            }
            yTop += bh + 6f * s;

            float quadW = (fullW - 18f * s) / 4f;
            if (InkGoldUI.DrawPrepButton(new Rect(lx, yTop, quadW, bh), "空降 T5 寒峰雪崖", F(11.5f)))
                QuickJumpToTier(5);
            if (InkGoldUI.DrawPrepButton(new Rect(lx + (quadW + 6f * s) * 1f, yTop, quadW, bh), "空降 T9 巨灵神", F(11.5f)))
                QuickJumpToTier(9);
            if (InkGoldUI.DrawPrepButton(new Rect(lx + (quadW + 6f * s) * 2f, yTop, quadW, bh),
                GodModeEnabled ? "无敌测试：开" : "无敌测试：关", F(11.5f)))
                ToggleGodMode();
            if (InkGoldUI.DrawPrepButton(new Rect(lx + (quadW + 6f * s) * 3f, yTop, quadW, bh), "还原纯净开荒档", F(11.5f)))
                ResetToPureFreshSave();
            yTop += bh + 10f * s;

            InkGoldUI.DrawFadeHairline(new Rect(panel.x + 14f * s, yTop - 4f * s, w - 28f * s, 1f), InkGoldUI.GoldSoft);
            float ly = yTop + 4f * s;
            float ry = yTop + 4f * s;

            // 左栏：战斗 3A 手感、神通与实景交互
            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "0.8s 敌击（测 [T] 玄石铜头弹反）", F(12f)))
            {
                pendingParryTestAt = Time.time + 0.8f;
                Toast.Show("敌将重击 0.8 秒后落下——立刻按 [T] 触发玄石熔金弹反！", 1.8f);
            }
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "满盈如意斗意（长按右键测擎天如意击）", F(12f)))
                StaffFocusStanceSystem.Instance?.DebugGrantFullFocus();
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "演练完美闪避 / 识破残影慢放", F(12f)))
                StaffFocusStanceSystem.Instance?.DebugTriggerPerfectDodge();
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "打开土地庙「葫芦调酒 / 泡酒物」", F(12f)))
            {
                ClosePanelOnly();
                GourdBrewSystem.Instance?.RefillCharges(silent: true);
                ShrineRestUI.EnsureExists().OpenBrewPanelDirectly(FindPlayer()?.gameObject);
            }
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "唤出「星官演武试炼」（单挑毕方/双妖/巨灵神）", F(12f)))
            {
                ClosePanelOnly();
                ShrineRestUI.EnsureExists().OpenSparPanelDirectly(FindPlayer()?.gameObject);
            }
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "召唤实模妖禽（测连招/架势/定身）", F(12f)))
                SpawnRealSparEnemy<GuardianMeleeAI>(PrefabEagleEnemy, "MON_CELESTIAL_GUARD", 1.75f);
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "召唤实模石狮守卫（镇阶试战）", F(12f)))
                SpawnRealSparEnemy<GuardianMeleeAI>(PrefabStoneLion, "MON_STONE_CONSTRUCT", 1.85f);
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "触发 Boss 登场篆字名牌 + 破防", F(12f)))
            {
                var hud = FindObjectOfType<CombatHUD>();
                hud?.ShowBossNameplate("巨灵神", "第九重双阙守将 · 宣花镇门", phaseCrack: true);
                var enemies = MythEnemyBase.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i] != null && !enemies[i].IsDead) enemies[i].AddPostureDamage(999f, "架势崩碎 · 处决窗口");
            }
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "摆放实景香炉 / 古碑 / 导雷桩", F(12f)))
                SpawnRealInteractiveSet();
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "预览重天入域书法横幅（卷首）", F(12f)))
                NineHeavenZoneBannerHUD.EnsureExists().ShowBanner("第九重 · 阊阖双阙", "宣花镇天门，金箍破九霄", "玖");
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "演练 Boss 斩杀慢镜横幅（大妖伏诛）", F(12f)))
                CinematicMilestoneBannerHUD.EnsureExists().ShowMilestone("诛", "大　妖　伏　诛", "第九重双阙守将 · 巨灵神 败退", InkGoldUI.GoldBright, 3.2f, triggerKillSlowMo: true);
            ly += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(lx, ly, colW, bh), "关闭 F7 调试台并清理临时物体", F(12f)))
                DestroySandbox();

            // 右栏：电影主界面、影集、9 场过场、对话机位、套装与法宝
            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "试看「冷开场直化 3A 活体主界面」", F(12f)))
            {
                IsActive = false;
                MainMenu.Instance?.PreviewColdOpenFromSandbox();
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "打开「影集影院 & 九门断史典籍」", F(12f)))
                CinematicGalleryUI.OpenGallery(0);
            ry += bh + 6f * s;

            var allCs = NineHeavenCutsceneCatalog.All;
            int totalCs = Mathf.Max(1, allCs.Count);
            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), $"轮播 L2 过场（第 {(previewCutsceneCursor % totalCs) + 1}/{totalCs} 幕）", F(12f)))
            {
                if (allCs.Count > 0)
                {
                    var cs = allCs[previewCutsceneCursor % allCs.Count];
                    previewCutsceneCursor = (previewCutsceneCursor + 1) % allCs.Count;
                    NineHeavenCutscenePlayer.PlayById(cs.id, forceReplay: true);
                }
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "测试 L1 电影正反打对话机位（玄衡）", F(12f)))
                DialogueManager.StartNpcDialogue("npc_t1_warden");
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "赠九重天五套装备 & 灵材（按 B）", F(12f)))
            {
                int[] gearIds =
                {
                    ItemDb.MakeGradedId(12, 0), ItemDb.MakeGradedId(41, 1), ItemDb.MakeGradedId(22, 0), ItemDb.MakeGradedId(61, 1),
                    ItemDb.MakeGradedId(521, 1), ItemDb.MakeGradedId(522, 1), ItemDb.MakeGradedId(523, 2), ItemDb.MakeGradedId(524, 1),
                    ItemDb.MakeGradedId(506, 0), ItemDb.MakeGradedId(501, 1), ItemDb.MakeGradedId(502, 1), ItemDb.MakeGradedId(503, 1),
                    ItemDb.MakeGradedId(511, 2), ItemDb.MakeGradedId(512, 2), ItemDb.MakeGradedId(513, 2), ItemDb.MakeGradedId(516, 2)
                };
                int added = 0;
                for (int i = 0; i < gearIds.Length; i++)
                    if (!Inventory.HasItemAnywhere(gearIds[i]) && Inventory.Add(gearIds[i], 1)) added++;
                Inventory.Add(91, 8);
                Inventory.Add(201, 8);
                Inventory.Add(202, 6);
                Inventory.Add(203, 6);
                Progress.AddEssence(900);
                Toast.Show($"已赠九重天 5 套阶梯披挂与灵材（新增 {added} 件）！按 B 检阅凤翅双翎冠与打磨升阶", 3.2f);
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "赠齐九卷《九门断史》（测巨灵彩蛋）", F(12f)))
            {
                for (int id = 301; id <= 309; id++)
                    if (Inventory.CountOf(id) == 0) Inventory.Add(id, 1);
                UnifiedSaveManager.SetWorldFlag("SKYBOOK_ALL_NINE", "1");
                UnifiedSaveManager.SetWorldFlag("FLAG_SKYBOOK_COMPLETE", "1");
                Toast.Show("已集齐九卷《九门断史》！可在影集第二页签全卷赏读", 2.4f);
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "赠四秘法宝铸材（B→法宝合铸葫芦）", F(12f)))
            {
                int added = TalismanController.GrantAllGourdFragmentsForSandbox();
                Progress.AddEssence(300);
                Sfx.Unlock();
                Toast.Show($"已集齐 4 枚秘境法宝铸材（新增 {added} 枚）与 300 灵蕴！按 B 切至「法宝」合铸【宣花聚灵葫芦】", 3.4f);
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "试看 3A 活体主界面循环页", F(12f)))
            {
                IsActive = false;
                MainMenu.Instance?.PreviewLivingMenuFromSandbox();
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "开启 [F6] 丹青留影 3A 拍照模式", F(12f)))
            {
                IsActive = false;
                PhotoModeController.EnsureExists().Open();
            }
            ry += bh + 6f * s;

            if (InkGoldUI.DrawPrepButton(new Rect(rx, ry, colW, bh), "打开「星官云台」3A 焚香休整古卷", F(12f)))
            {
                IsActive = false;
                ShrineRestUI.EnsureExists().Open(null, FindPlayer() != null ? FindPlayer().gameObject : null, "青松古门 · 星官云台");
            }
        }
    }
}
