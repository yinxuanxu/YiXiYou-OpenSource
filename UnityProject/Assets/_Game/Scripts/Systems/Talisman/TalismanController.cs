using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Talisman
{
    /// <summary>
    /// 独立《西游法宝》主动施放与运行时驱动器（默认热键 [Y]，零键位冲突）：
    /// - 宣花聚灵葫芦：瞬回 32% 气血 + 40 法力 + 6 秒 +15% 暴击增益；
    /// - 雷泽紫金铃：8.5m 雷火震波重创并破防硬直周围妖邪 2.2 秒；
    /// - 混元珍珠伞：7 秒 60% 减伤护罩 + 80% 吸收伤害近身金雷反震；
    /// - 自动持久化到 UnifiedSaveManager 世界标志（TALISMAN_OWNED:<id> / TALISMAN_EQUIPPED），零存档结构破坏。
    /// </summary>
    public sealed class TalismanController : MonoBehaviour
    {
        const string OwnedPrefix = "TALISMAN_OWNED:";
        const string EquippedFlagKey = "TALISMAN_EQUIPPED";
        const string ForgedBonusPrefix = "TALISMAN_FORGED_FOUR_MYTHS:";

        public KeyCode castKey = KeyCode.Y;

        [Header("可选替换 3A 法宝特效 / 高模 Prefab（留空自动查找 Resources/VFX3A/VFX_Talisman_*）")]
        public GameObject customGourdVfxPrefab;
        public GameObject customThunderBellVfxPrefab;
        public GameObject customUmbrellaVfxPrefab;

        public static TalismanController Instance { get; private set; }
        public static event Action<string> TalismanCast;
        public static event Action<string> TalismanUnlocked;

        Damageable playerHealth;
        ManaPool playerMana;
        Transform playerTransform;

        float cooldownUntil;
        float gourdCritUntil;
        float umbrellaShieldUntil;
        float nextUnlockPollAt;
        Light activeWardLight;
        GameObject activeWardGo;

        // 3A UGUI 右下角 [Y] 法宝徽章缓存（零每帧 GC）
        Canvas talHudCanvas;
        CanvasGroup talHudGroup;
        Material talPaperMat;
        Material talGoldBarMat;
        RawImage talIconRaw;
        Text talNameText;
        Text talStatusText;
        Image talCdFill;
        string lastTalId = "";
        string lastTalSub = "";

        static readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

        public string EquippedId => UnifiedSaveManager.GetWorldFlag(EquippedFlagKey, "");
        public TalismanDef EquippedDef => TalismanCatalog.Get(EquippedId);
        public float CooldownRemaining => Mathf.Max(0f, cooldownUntil - Time.time);
        public bool IsUmbrellaActive => Time.time < umbrellaShieldUntil;
        public bool IsGourdSurgeActive => Time.time < gourdCritUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            TalismanCast = null;
            TalismanUnlocked = null;
            iconCache.Clear();
        }

        public static TalismanController EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<TalismanController>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<TalismanController>();
            return Instance;
        }

        public static Texture2D GetIcon(TalismanDef def)
        {
            if (def == null || string.IsNullOrEmpty(def.iconResource)) return null;
            if (iconCache.TryGetValue(def.iconResource, out var tex)) return tex;
            tex = Resources.Load<Texture2D>(def.iconResource);
            iconCache[def.iconResource] = tex;
            return tex;
        }

        public static bool IsOwned(string id)
        {
            return !string.IsNullOrEmpty(id) && UnifiedSaveManager.HasWorldFlag(OwnedPrefix + id);
        }

        public static bool Unlock(string id, bool autoEquipIfEmpty = true, bool showToast = true)
        {
            var def = TalismanCatalog.Get(id);
            if (def == null || def.reservedFutureChapter) return false;
            if (IsOwned(id)) return false;

            UnifiedSaveManager.SetWorldFlag(OwnedPrefix + id, "1");
            if (autoEquipIfEmpty && string.IsNullOrEmpty(UnifiedSaveManager.GetWorldFlag(EquippedFlagKey, "")))
                UnifiedSaveManager.SetWorldFlag(EquippedFlagKey, id);

            TalismanUnlocked?.Invoke(id);
            if (showToast)
            {
                Sfx.Unlock();
                Toast.Show($"获西游法宝【{def.name}】！按 [Y] 祭宝，或于「法宝」页签切换", 3.4f);
            }
            return true;
        }

        public static bool Equip(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                UnifiedSaveManager.SetWorldFlag(EquippedFlagKey, "");
                Toast.Show("已卸下当前法宝", 1.4f);
                return true;
            }
            var def = TalismanCatalog.Get(id);
            if (def == null || def.reservedFutureChapter || !IsOwned(id)) return false;
            UnifiedSaveManager.SetWorldFlag(EquippedFlagKey, id);
            Sfx.Skill();
            Toast.Show($"已佩带法宝【{def.name}】 · 按 [Y] 祭起", 1.8f);
            return true;
        }

        public static bool IsFragmentOwned(TalismanFragmentDef frag)
        {
            return frag != null && !string.IsNullOrEmpty(frag.flagId) && UnifiedSaveManager.HasWorldFlag(frag.flagId);
        }

        public static void GetFragmentProgress(TalismanDef def, out int ownedCount, out int totalCount)
        {
            ownedCount = 0;
            totalCount = def != null && def.forgeFragments != null ? def.forgeFragments.Length : 0;
            if (totalCount == 0) return;
            for (int i = 0; i < totalCount; i++)
                if (IsFragmentOwned(def.forgeFragments[i])) ownedCount++;
        }

        public static bool GrantFragment(string flagId, string displayName, bool showToast = true)
        {
            if (string.IsNullOrEmpty(flagId) || UnifiedSaveManager.HasWorldFlag(flagId)) return false;
            UnifiedSaveManager.SetWorldFlag(flagId, "1");
            if (showToast)
            {
                Sfx.Unlock();
                var gourd = TalismanCatalog.Get(TalismanCatalog.IdGourd);
                GetFragmentProgress(gourd, out int done, out int total);
                string tail = done >= total ? "四材已齐！按 B 切至「法宝」亲手合铸【宣花聚灵葫芦】！" : $"（法宝铸材 {done}/{total}）";
                Toast.Show($"秘境伏诛 · 获法宝铸材【{displayName}】{tail}", 3.5f);
            }
            return true;
        }

        public static bool TryForgeTalisman(string id)
        {
            var def = TalismanCatalog.Get(id);
            if (def == null || def.reservedFutureChapter || IsOwned(id)) return false;

            GetFragmentProgress(def, out int done, out int total);
            if (total > 0 && done < total)
            {
                Toast.Show($"秘境铸材未齐（{done}/{total}），须先集齐全部残件方可合铸", 2.0f);
                return false;
            }

            int essNeed = Mathf.Max(0, def.forgeEssenceCost);
            if (essNeed > 0 && Progress.Essence < essNeed)
            {
                Toast.Show($"灵蕴不足：炉火合铸需要 {essNeed} 灵蕴", 1.8f);
                return false;
            }

            if (essNeed > 0 && !Progress.TrySpendEssence(essNeed)) return false;
            UnifiedSaveManager.SetWorldFlag(ForgedBonusPrefix + id, "1");
            Unlock(id, autoEquipIfEmpty: true, showToast: false);
            NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.06f);
            Sfx.Unlock();
            Toast.Show($"四秘归炉 · 合铸成宝【{def.name}】！（探索亲铸冷却 -4s，按 [Y] 祭起）", 3.6f);
            return true;
        }

        public static int GrantAllGourdFragmentsForSandbox()
        {
            var gourd = TalismanCatalog.Get(TalismanCatalog.IdGourd);
            if (gourd == null || gourd.forgeFragments == null) return 0;
            int added = 0;
            for (int i = 0; i < gourd.forgeFragments.Length; i++)
                if (GrantFragment(gourd.forgeFragments[i].flagId, gourd.forgeFragments[i].name, showToast: false))
                    added++;
            return added;
        }

        public static int UnlockAllNineHeavenTalismans()
        {
            GrantAllGourdFragmentsForSandbox();
            int added = 0;
            for (int i = 0; i < TalismanCatalog.All.Length; i++)
            {
                var d = TalismanCatalog.All[i];
                if (!d.reservedFutureChapter && Unlock(d.id, autoEquipIfEmpty: true, showToast: false))
                    added++;
            }
            return added;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            if (!Application.isBatchMode) EnsureTalismanHudUgui();
        }

        void OnEnable()
        {
            Instance = this;
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;
            BindPlayer();
        }

        void OnDisable()
        {
            CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            UnbindPlayer();
            ClearWardVisual();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnbindPlayer();
            ClearWardVisual();
            Ui3ACanvasFactory.SafeDestroyMaterial(ref talPaperMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref talGoldBarMat);
        }

        void EnsureTalismanHudUgui()
        {
            if (talHudCanvas != null) return;
            talHudCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_TalismanHudCanvas",
                Ui3ACanvasFactory.SortHudBase + 8, interactive: false, out talHudGroup);
            talHudGroup.alpha = 0f;
            talHudCanvas.enabled = false;

            // 亮景（第一重石板 / T5 雪崖 / T9 云海）柔和径向暗晕托底，alpha 0.38，边缘 100% 透明不可见
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(talHudCanvas.transform, "TalismanReadabilityHalo",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-14f, 32f), new Vector2(168f, 168f), maxAlpha: 0.38f);

            // V3.1 右下统一仪轨主法宝方格（64×64 哑光深炭格 + 1px 亮银边 + 顶部 2px 朱砂微标，与左侧 4 神通拉宽呼吸距）
            var cardRt = Ui3ACanvasFactory.CreateRect(talHudCanvas.transform, "TalismanCard",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-56f, 64f), new Vector2(64f, 88f));

            // 左侧 1px 极细竖分隔线（拉宽 6px 呼吸间距，杜绝法宝名与神通名拥挤）
            Ui3ACanvasFactory.CreateImage(cardRt, "LeftDivider",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-22f, -6f), new Vector2(1f, 52f), Ui3ACanvasFactory.HairlineSoft);

            var slotBox = Ui3ACanvasFactory.CreateImage(cardRt, "SlotBox",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(64f, 64f), new Color(0.075f, 0.082f, 0.094f, 0.88f));
            Ui3ACanvasFactory.CreateBorderFrame(slotBox.transform, Ui3ACanvasFactory.HairlineBright, 1f);
            Ui3ACanvasFactory.CreateImage(slotBox.transform, "TopCinnabar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(20f, 2f), Ui3ACanvasFactory.CinnabarAccent);

            talIconRaw = Ui3ACanvasFactory.CreateRawImage(slotBox.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(44f, 44f), null, Color.white);

            talCdFill = Ui3ACanvasFactory.CreateImage(slotBox.transform, "ReadyBar",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(1f, 1f), new Vector2(-2f, 2.5f), Ui3ACanvasFactory.PureWhite);
            talCdFill.type = Image.Type.Filled;
            talCdFill.fillMethod = Image.FillMethod.Horizontal;
            talCdFill.fillAmount = 1f;

            var keyBg = Ui3ACanvasFactory.CreateImage(slotBox.transform, "KeyBadge",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(22f, 19f), new Color(0.04f, 0.048f, 0.055f, 0.94f));
            Ui3ACanvasFactory.CreateBorderFrame(keyBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            talStatusText = Ui3ACanvasFactory.CreateText(keyBg.transform, "Status",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, "Y",
                Ui3ACanvasFactory.SansMediumFont, 11, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

            talNameText = Ui3ACanvasFactory.CreateText(cardRt, "Name",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f), new Vector2(96f, 20f), "", Ui3ACanvasFactory.SansMediumFont, 13,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);
        }

        void BindPlayer()
        {
            UnbindPlayer();
            var tc = FindObjectOfType<TravelController>();
            if (tc == null) return;
            playerTransform = tc.transform;
            playerHealth = tc.GetComponent<Damageable>();
            playerMana = tc.GetComponent<ManaPool>();
            if (playerHealth != null)
                playerHealth.Damaged += HandlePlayerDamaged;
        }

        void UnbindPlayer()
        {
            if (playerHealth != null)
                playerHealth.Damaged -= HandlePlayerDamaged;
            playerHealth = null;
            playerMana = null;
            playerTransform = null;
        }

        void HandleEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            string id = (monsterId ?? "").ToUpperInvariant();
            var gourd = TalismanCatalog.Get(TalismanCatalog.IdGourd);
            if (gourd != null && gourd.forgeFragments != null)
            {
                // 1. 四大偏路隐藏秘境 Boss 各自掉落对应 1 枚法宝残件（古葫青藤胚 / 玉露净瓶塞 / 赤火铜云箍 / 九霄雷丝绦）
                for (int i = 0; i < gourd.forgeFragments.Length; i++)
                {
                    var frag = gourd.forgeFragments[i];
                    if (id == frag.sourceBossId || (frag.sourceBossId == "MON_BIFANG_WARDEN" && id.Contains("BIFANG"))
                        || (frag.sourceBossId == "MON_KUI_THUNDER" && id.Contains("KUI_")))
                    {
                        GrantFragment(frag.flagId, frag.name, showToast: true);
                        return;
                    }
                }
            }

            // 2. 纯主线保底：击败第九重终局 Boss 巨灵神时，直接补齐所缺残件并允许立刻合铸【宣花聚灵葫芦】
            if (id == "MON_JULINGSHEN_BOSS" || id.Contains("JULINGSHEN"))
            {
                int filled = GrantAllGourdFragmentsForSandbox();
                if (!IsOwned(TalismanCatalog.IdGourd))
                {
                    if (filled > 0)
                        Toast.Show("断斧聚灵 · 已补齐【宣花聚灵葫芦】全部秘境铸材！按 B 切至「法宝」合铸", 3.6f);
                    else
                        Unlock(TalismanCatalog.IdGourd, true, true);
                }
            }
        }

        void HandlePlayerDamaged(DamageInfo info)
        {
            if (!IsUmbrellaActive || playerHealth == null || !playerHealth.IsAlive || info.amount <= 0f)
                return;

            // 【混元珍珠伞】减免 60% 来袭伤害，并将吸收量的 80% 化作金雷反震 5m 内妖邪
            float absorbed = info.amount * 0.60f;
            playerHealth.Heal(absorbed);

            float reflectDmg = Mathf.Clamp(absorbed * 0.80f + 16f, 18f, 110f);
            Vector3 center = playerTransform != null ? playerTransform.position : Vector3.zero;
            var all = MythEnemyBase.ActiveEnemies;
            int hits = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var enemy = all[i];
                if (enemy == null || enemy.IsDead) continue;
                if (Vector3.Distance(center, enemy.transform.position) <= 5.2f && enemy.Health != null)
                {
                    enemy.Health.TakeDamage(new DamageInfo
                    {
                        amount = reflectDmg,
                        heavy = false,
                        isDot = true,
                        hitPoint = enemy.transform.position + Vector3.up * 1.2f
                    });
                    hits++;
                }
            }

            if (hits > 0)
            {
                NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.25f);
                CombatFeelJuice.TriggerLightHit(Vector3.up);
            }
        }

        void Update()
        {
            if (playerHealth == null) BindPlayer();

            // 维持葫芦 6 秒暴击增幅（与幻焰瞬步共存时取较大值，避免覆盖归零）
            if (IsGourdSurgeActive && Inventory.TemporaryCritBonus < 0.15f)
                Inventory.TemporaryCritBonus = 0.15f;

            // 更新混元珍珠伞护罩光效跟随
            if (IsUmbrellaActive && playerTransform != null)
            {
                EnsureWardVisual();
                if (activeWardGo != null)
                    activeWardGo.transform.position = playerTransform.position + Vector3.up * 1.35f;
                if (activeWardLight != null)
                    activeWardLight.intensity = 2.6f + Mathf.Sin(Time.time * 7f) * 0.45f;
            }
            else if (activeWardGo != null)
            {
                ClearWardVisual();
            }

            // 低频检查旧档兼容：若玩家已完成四秘或击败巨灵神，补齐所缺铸材供在「法宝」页签亲手合铸
            if (Time.unscaledTime >= nextUnlockPollAt)
            {
                nextUnlockPollAt = Time.unscaledTime + 1.5f;
                if (!IsOwned(TalismanCatalog.IdGourd))
                {
                    AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);
                    if ((optTotal > 0 && optDone >= optTotal) || UnifiedSaveManager.HasWorldFlag("FLAG_JULINGSHEN_DEFEATED"))
                        GrantAllGourdFragmentsForSandbox();
                }
            }

            UpdateTalismanHudUgui();

            if (MainMenu.IsOpen || GameFlow.IsPausedModal || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
                return;

            bool padCast = !InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKeyDown(KeyCode.JoystickButton5);
            if (Input.GetKeyDown(castKey) || padCast)
                TryCastEquipped();
        }

        void UpdateTalismanHudUgui()
        {
            if (talHudCanvas == null) return;
            var def = EquippedDef;
            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || def == null
                     || HudImmersionCoordinator.ShouldHideAllHud || GameFlow.IsPausedModal || InkGoldUI.IsAnyModalOpen;
            if (talHudCanvas.enabled == hide) talHudCanvas.enabled = !hide;
            if (hide) return;

            bool onCd = CooldownRemaining > 0.05f;
            bool buffActive = (def.id == TalismanCatalog.IdPearlUmbrella && IsUmbrellaActive)
                           || (def.id == TalismanCatalog.IdGourd && IsGourdSurgeActive);
            float hudA = HudImmersionCoordinator.GetCombatHudAlpha(playerHealth, playerMana, buffActive || onCd);
            talHudGroup.alpha = hudA;

            if (def.id != lastTalId)
            {
                lastTalId = def.id;
                if (talNameText != null) talNameText.text = def.name;
                if (talIconRaw != null)
                {
                    // 优先使用 V3.1 单色银金法宝图标，与左侧 4 枚单色银金神通徽章 100% 视觉同源，彻底消除纯字方格！
                    talIconRaw.texture = Ui3ACanvasFactory.GetV3TalismanIcon(def.id) ?? GetIcon(def);
                }
            }

            if (talIconRaw != null)
                talIconRaw.color = onCd ? new Color(1f, 1f, 1f, 0.45f) : Color.white;

            string glyph = InputPromptAdapter.GetGlyph(GamePromptAction.Talisman).Replace("[", "").Replace("]", "").Replace("(", "").Replace(")", "");
            string sub = onCd ? $"{Mathf.CeilToInt(CooldownRemaining)}" : glyph;
            if (sub != lastTalSub)
            {
                lastTalSub = sub;
                if (talStatusText != null)
                {
                    talStatusText.text = sub;
                    talStatusText.color = buffActive ? Ui3ACanvasFactory.WarmGoldAccent : (onCd ? Ui3ACanvasFactory.StoneGrey : Ui3ACanvasFactory.PureWhite);
                }
            }

            if (talCdFill != null)
            {
                talCdFill.fillAmount = onCd && def.cooldownSec > 0.1f
                    ? (1f - Mathf.Clamp01(CooldownRemaining / def.cooldownSec))
                    : 1f;
                Ui3ACanvasFactory.SetGoldCharge(talGoldBarMat, buffActive ? 0.95f : (onCd ? 0.05f : 0.45f));
            }
        }

        public bool TryCastEquipped()
        {
            var def = EquippedDef;
            if (def == null)
            {
                Toast.Show("尚未佩带西游法宝（按 B 切至「法宝」页签佩带，或按 F7 提前试玩）", 2.0f);
                return false;
            }
            if (Time.time < cooldownUntil)
            {
                Toast.Show($"【{def.name}】灵力回转中（{CooldownRemaining:0.0}s）", 1.2f);
                return false;
            }
            if (playerMana != null && !playerMana.Has(def.manaCost))
            {
                Sfx.NoMana();
                Toast.Show($"法力不足，祭起【{def.name}】需 {def.manaCost:0} 法力", 1.5f);
                return false;
            }

            if (playerMana != null) playerMana.TrySpend(def.manaCost);
            float effectiveCd = def.cooldownSec;
            if (def.id == TalismanCatalog.IdGourd && UnifiedSaveManager.HasWorldFlag(ForgedBonusPrefix + def.id))
                effectiveCd = Mathf.Max(14f, def.cooldownSec - 4f);
            cooldownUntil = Time.time + effectiveCd;

            Vector3 origin = playerTransform != null ? playerTransform.position : Vector3.zero;
            var audio = NineHeavenAudioDirector.EnsureExists();

            switch (def.id)
            {
                case TalismanCatalog.IdGourd:
                    if (playerHealth != null && playerHealth.IsAlive)
                        playerHealth.Heal(playerHealth.maxHealth * 0.32f);
                    if (playerMana != null)
                        playerMana.Restore(40f);
                    gourdCritUntil = Time.time + 6.0f;
                    audio.PlayOneShot("VFX3A/Audio/SFX3A_Gourd_UncorkSuck", 0.82f, 1.0f);
                    audio.PlayWorldInteractSfx("SkyGateWaypointIgnite", 1.12f);
                    if (Vfx3ARegistry.TrySpawnOneShot(customGourdVfxPrefab, Vfx3ARegistry.KeyTalismanGourd, origin + Vector3.up * 1.1f, Quaternion.identity, 6.2f) == null
                        && Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnTalismanGourd3A(playerTransform) == null)
                        Vfx.PerfectDodgeBurst(origin + Vector3.up * 1.1f);
                    Toast.Show("祭起【宣花聚灵葫芦】 · 气血 +32% · 灵力 +40 · 暴击 +15%！", 2.4f);
                    break;

                case TalismanCatalog.IdThunderBell:
                {
                    int hitCount = 0;
                    var all = MythEnemyBase.ActiveEnemies;
                    for (int i = 0; i < all.Count; i++)
                    {
                        var enemy = all[i];
                        if (enemy == null || enemy.IsDead) continue;
                        if (Vector3.Distance(origin, enemy.transform.position) <= 8.5f)
                        {
                            if (enemy.Health != null)
                            {
                                float dmg = Mathf.Min(220f, 65f + enemy.Health.maxHealth * 0.12f);
                                enemy.Health.TakeDamage(new DamageInfo
                                {
                                    amount = dmg,
                                    heavy = true,
                                    isDot = false,
                                    hitPoint = enemy.transform.position + Vector3.up * 1.3f
                                });
                            }
                            enemy.ApplyExternalStagger(2.2f, 0f, "雷泽紫金铃震魂");
                            hitCount++;
                        }
                    }
                    audio.PlayOneShot("VFX3A/Audio/SFX3A_PurpleBell_ThunderRing", 0.90f, 1.0f);
                    audio.PlayWorldInteractSfx("BronzeBellHit", 0.94f);
                    CombatFeelJuice.TriggerStaggerBreak(origin, hitCount > 0);
                    if (Vfx3ARegistry.TrySpawnOneShot(customThunderBellVfxPrefab, Vfx3ARegistry.KeyTalismanThunderBell, origin + Vector3.up * 0.6f, Quaternion.identity, 4.0f) == null
                        && Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnTalismanThunderBell3A(playerTransform) == null)
                        Vfx.HeavySmash(origin + Vector3.up * 0.6f, Vector3.up, 1.35f);
                    Toast.Show(hitCount > 0
                        ? $"祭起【雷泽紫金铃】 · 紫电惊魂破防 {hitCount} 名妖邪！"
                        : "祭起【雷泽紫金铃】 · 紫电雷波震荡八方！", 2.2f);
                    break;
                }

                case TalismanCatalog.IdPearlUmbrella:
                    umbrellaShieldUntil = Time.time + 7.0f;
                    EnsureWardVisual();
                    audio.PlayOneShot("VFX3A/Audio/SFX3A_PearlUmbrella_OpenWard", 0.86f, 1.0f);
                    audio.PlayWorldInteractSfx("SkyGateWaypointIgnite", 0.88f);
                    if (Vfx3ARegistry.TrySpawnOneShot(customUmbrellaVfxPrefab, Vfx3ARegistry.KeyTalismanUmbrella, origin + Vector3.up * 1.2f, Quaternion.identity, 7.2f) == null)
                        Vfx.PerfectDodgeBurst(origin + Vector3.up * 1.2f);
                    Toast.Show("祭起【混元珍珠伞】 · 7 秒减伤 60% 并金雷反震近敌！", 2.4f);
                    break;
            }

            TalismanCast?.Invoke(def.id);
            return true;
        }

        void EnsureWardVisual()
        {
            if (activeWardGo != null) return;
            activeWardGo = new GameObject("Talisman_PearlUmbrellaWard");
            activeWardLight = activeWardGo.AddComponent<Light>();
            activeWardLight.type = LightType.Point;
            activeWardLight.color = new Color(0.56f, 0.88f, 0.84f);
            activeWardLight.range = 6.2f;
            activeWardLight.intensity = 2.6f;
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.AttachTalismanUmbrella3A(activeWardGo.transform);
        }

        void ClearWardVisual()
        {
            if (activeWardGo != null)
            {
                Destroy(activeWardGo);
                activeWardGo = null;
                activeWardLight = null;
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || GameFlow.IsPausedModal || InkGoldUI.IsAnyModalOpen) return;
            var def = EquippedDef;
            if (def == null) return;

            GUI.depth = 12;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);

            bool onCd = CooldownRemaining > 0.05f;
            bool buffActive = (def.id == TalismanCatalog.IdPearlUmbrella && IsUmbrellaActive)
                           || (def.id == TalismanCatalog.IdGourd && IsGourdSurgeActive);
            float hudA = HudImmersionCoordinator.GetCombatHudAlpha(playerHealth, playerMana, buffActive || onCd);
            if (hudA <= 0.01f) return;

            Color prevGuiCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hudA);

            // 屏幕右下侧紧凑乌丝栏法宝徽章（严格通过 HudImmersionCoordinator 对齐，与经典神通和棍势零重叠）
            Rect r = HudImmersionCoordinator.GetTalismanCardRect(s);

            InkGoldUI.DrawUisilanSlot(r, buffActive, false, true, buffActive ? InkGoldUI.GoldBright : def.accentColor);

            var icon = GetIcon(def);
            Rect iconR = new Rect(r.x + 7f * s, r.y + 7f * s, 40f * s, 40f * s);
            if (icon != null)
                InkGoldUI.DrawTex(iconR, icon, onCd ? 0.42f : 0.96f);

            InkGoldUI.DrawText(new Rect(iconR.xMax + 7f * s, r.y + 6f * s, r.width - 58f * s, 20f * s),
                def.name, InkGoldUI.ScrollFont, F(13f),
                onCd ? InkGoldUI.PrepMuted : InkGoldUI.Ivory, TextAnchor.MiddleLeft);

            string sub = buffActive ? "护体生效中"
                       : (onCd ? $"调息 {CooldownRemaining:0.0}s" : "[Y] 祭宝就绪");
            InkGoldUI.DrawText(new Rect(iconR.xMax + 7f * s, r.y + 27f * s, r.width - 58f * s, 18f * s),
                sub, InkGoldUI.SansFont, F(11.5f),
                buffActive ? InkGoldUI.GoldBright : (onCd ? InkGoldUI.InkMuted : InkGoldUI.KunlunCyan),
                TextAnchor.MiddleLeft);

            if (onCd && def.cooldownSec > 0.1f)
            {
                float ratio = 1f - Mathf.Clamp01(CooldownRemaining / def.cooldownSec);
                InkGoldUI.Fill(new Rect(r.x + 2f, r.yMax - 3f, (r.width - 4f) * ratio, 2f), def.accentColor);
            }
            GUI.color = prevGuiCol;
        }
    }
}
