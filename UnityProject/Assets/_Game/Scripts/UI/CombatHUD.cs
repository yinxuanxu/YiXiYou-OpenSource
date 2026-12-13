using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》商业级 3A 战斗 HUD（UGUI + UI3A_FrostedPaperPanel + UI3A_GoldFoilFlow + UI3A_InkWashDissolve 版）：
    /// - 左下角：宣纸柔边暗框 + 朱砂篆印等级章 + 气血/法力/灵蕴三槽（带魂类延迟红条受击缓冲 + 鎏金刻度）；
    /// - 顶部中央：统一承接巨灵神 / 秘境异兽 / 守关妖王史诗长血槽（鎏金流光 + 延迟红条 + 架势条 + 朱砂名章）；
    /// - Boss 登场水墨晕染名牌横幅（UI3A_InkWashDissolve 真实晕染）；
    /// - 保留世界空间小怪血条与暴击飘字，及 UseLegacyOnGuiFallback 应急开关与全部公共 API。
    /// </summary>
    public class CombatHUD : MonoBehaviour
    {
        public Damageable player;
        public TravelCombat combat;
        public ManaPool mana;

        [Header("配色")]
        public Color blood = new Color(0.80f, 0.20f, 0.17f, 1f);
        public Color hpBack = new Color(0.10f, 0.08f, 0.07f, 0.85f);
        public Color gold = new Color(0.92f, 0.73f, 0.30f, 1f);
        public Color textLight = new Color(0.96f, 0.92f, 0.84f, 1f);

        [Header("Boss 血条出现距离")]
        public float bossShowRange = 22f;
        public float bossHideRange = 28f;

        class Popup
        {
            public string text;
            public Vector3 world;
            public float born;
            public float duration;
            public Color color;
            public int size;
            public bool heavy;
        }

        struct GhostState
        {
            public float pct;
            public float holdUntil;
        }

        readonly List<Popup> popups = new List<Popup>();
        readonly List<TravelEnemyAI> enemies = new List<TravelEnemyAI>();
        readonly Dictionary<int, GhostState> enemyGhosts = new Dictionary<int, GhostState>();

        Camera cam;
        Transform cachedPlayerTf;
        float refreshAt;

        float hpGhostPct = 1f;
        float hpGhostHoldUntil;
        float bossGhostPct = 1f;
        float bossGhostHoldUntil;
        float bossBarAlpha;

        float playerHudAlpha = 1f;
        string bossNameplateTitle;
        string bossNameplateSubtitle;
        float bossNameplateTimer;
        bool bossNameplatePhaseCrack;
        readonly HashSet<string> shownBossNameplates = new HashSet<string>();

        // 3A UGUI 节点缓存（零每帧 GC）
        Canvas hudCanvas;
        CanvasGroup hudRootGroup;
        CanvasGroup playerStatusGroup;
        Material playerPaperMat;
        Text levelSealText;
        Ui3ACanvasFactory.DualFillBarRefs hpBar;
        Ui3ACanvasFactory.DualFillBarRefs mpBar;
        Ui3ACanvasFactory.DualFillBarRefs expBar;
        Text hpNumText;
        Text essenceText;
        Text gourdText;
        Text gourdBuffText;
        readonly Image[] gourdChargePips = new Image[6];
        int lastHpCur = -1, lastHpMax = -1, lastEssence = -1, lastLevel = -1;
        int lastGourdCur = -1, lastGourdMax = -1;
        string lastGourdWineId = "";
        string lastGourdBuff = "";
        bool lastGourdPad;

        // 史诗 Boss 顶部血条 UGUI
        CanvasGroup bossBarGroup;
        Material bossInkBackMat;
        Text bossSealGlyph;
        Text bossTitleText;
        Text bossSubText;
        Ui3ACanvasFactory.DualFillBarRefs bossHpBar;
        Image bossPostureFill;
        RectTransform bossPostureRoot;
        string lastBossTitleStr = "";
        string lastBossSubStr = "";

        // Boss 登场水墨名牌 UGUI
        CanvasGroup nameplateGroup;
        Material nameplateInkMat;
        Text nameplateTitleText;
        Text nameplateSubText;

        public bool HasUguiBuilt => hudCanvas != null;

        void Start()
        {
            cam = Camera.main;
            if (player == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) player = tc.GetComponent<Damageable>();
            }
            if (player != null)
            {
                cachedPlayerTf = player.transform;
                if (mana == null) mana = player.GetComponent<ManaPool>();
                if (combat == null) combat = player.GetComponent<TravelCombat>();
                hpGhostPct = player.HealthPercent;
            }
            RefreshTargets();
            if (!Application.isBatchMode) EnsureUgui();

            CombatEventBus.OnEnemyEngaged -= HandleBossEngagedNameplate;
            CombatEventBus.OnEnemyEngaged += HandleBossEngagedNameplate;
        }

        void EnsureUgui()
        {
            if (hudCanvas != null) return;
            hudCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_CombatHudCanvas",
                Ui3ACanvasFactory.SortHudBase, interactive: false, out hudRootGroup);

            // 1. 左下角（V3.1 东方极简高定：彻底移除模糊黑盒，28px 朱砂小印 + 超细锐利三槽 + 净白清晰数字）
            var playerRoot = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "PlayerStatusPanel",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(56f, 46f), new Vector2(590f, 68f));
            playerStatusGroup = playerRoot.gameObject.AddComponent<CanvasGroup>();
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(playerRoot, "PlayerHudHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(690f, 142f), maxAlpha: 0.38f);

            Ui3ACanvasFactory.CreateV3TinySeal(playerRoot, "LevelSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -4f), 28f, "壹", out levelSealText);

            hpBar = Ui3ACanvasFactory.CreateDualFillBar(playerRoot, "HpBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(42f, -6f), new Vector2(312f, 8f),
                Ui3ACanvasFactory.PureWhite, Ui3ACanvasFactory.DelayedDamageRed, useGoldFoilOnMain: false);
            if (hpBar.trimImage != null) hpBar.trimImage.color = Ui3ACanvasFactory.HairlineSoft;

            mpBar = Ui3ACanvasFactory.CreateDualFillBar(playerRoot, "ManaBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(42f, -20f), new Vector2(248f, 5f),
                new Color(0.54f, 0.75f, 0.82f, 0.94f), new Color(0.72f, 0.86f, 0.92f, 0.65f), useGoldFoilOnMain: false);
            if (mpBar.trimImage != null) mpBar.trimImage.color = Ui3ACanvasFactory.HairlineFaint;

            expBar = Ui3ACanvasFactory.CreateDualFillBar(playerRoot, "EssenceBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(42f, -30f), new Vector2(196f, 3.5f),
                Ui3ACanvasFactory.WarmGoldAccent, Ui3ACanvasFactory.PureWhite, useGoldFoilOnMain: false);
            if (expBar.trimImage != null) expBar.trimImage.enabled = false;

            hpNumText = Ui3ACanvasFactory.CreateText(playerRoot, "HpReadout",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(364f, -10f), new Vector2(110f, 22f), "120 / 120", Ui3ACanvasFactory.SansMediumFont, 15,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            essenceText = Ui3ACanvasFactory.CreateText(playerRoot, "EssenceReadout",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(42f, 2f), new Vector2(138f, 20f), "灵蕴  0", Ui3ACanvasFactory.SansMediumFont, 14,
                Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft);

            gourdText = Ui3ACanvasFactory.CreateText(playerRoot, "GourdReadout",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(182f, 2f), new Vector2(214f, 20f), "葫  5/5  [1/U]", Ui3ACanvasFactory.SansMediumFont, 14,
                Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft);

            // 极简黑神话式暖金葫芦酒量微刻度（6 槽按当前葫芦上限自动显隐，0-GC 增量刷新）
            for (int i = 0; i < gourdChargePips.Length; i++)
            {
                var pip = Ui3ACanvasFactory.CreateImage(playerRoot, "GourdPip_" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                    new Vector2(400f + i * 10f, 11f), new Vector2(6f, 10f),
                    Ui3ACanvasFactory.WarmGoldAccent);
                pip.gameObject.SetActive(i < 5);
                gourdChargePips[i] = pip;
            }

            gourdBuffText = Ui3ACanvasFactory.CreateText(playerRoot, "GourdBuffReadout",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(468f, 2f), new Vector2(142f, 20f), "", Ui3ACanvasFactory.SansMediumFont, 13,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleLeft);

            // 2. 顶部中央（V3.1 极致克制 8px 锐利 Boss 长血条 + 思源宋体 SemiBold 净白名号，零糊黑块）
            var bossRoot = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "BossEpicBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(740f, 96f));
            bossBarGroup = bossRoot.gameObject.AddComponent<CanvasGroup>();
            bossBarGroup.alpha = 0f;
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(bossRoot, "BossBarHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(880f, 152f), maxAlpha: 0.38f);

            Ui3ACanvasFactory.CreateV3TinySeal(bossRoot, "BossSeal",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-248f, -18f), 26f, "将", out bossSealGlyph);

            bossTitleText = Ui3ACanvasFactory.CreateText(bossRoot, "BossName",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 38f), "", Ui3ACanvasFactory.SerifBoldFont, 28,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

            bossHpBar = Ui3ACanvasFactory.CreateDualFillBar(bossRoot, "BossHpFill",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -44f), new Vector2(680f, 8f),
                new Color(0.74f, 0.18f, 0.15f, 0.98f), Ui3ACanvasFactory.DelayedDamageRed, useGoldFoilOnMain: false);
            if (bossHpBar.trimImage != null) bossHpBar.trimImage.color = Ui3ACanvasFactory.HairlineSoft;

            bossPostureRoot = Ui3ACanvasFactory.CreateRect(bossRoot, "BossPostureBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -57f), new Vector2(440f, 2.5f));
            Ui3ACanvasFactory.CreateImage(bossPostureRoot, "PostureBg",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(1f, 1f, 1f, 0.20f));
            bossPostureFill = Ui3ACanvasFactory.CreateImage(bossPostureRoot, "PostureFill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero,
                Ui3ACanvasFactory.PureWhite);
            bossPostureFill.type = Image.Type.Filled;
            bossPostureFill.fillMethod = Image.FillMethod.Horizontal;
            bossPostureFill.fillAmount = 0f;

            bossSubText = Ui3ACanvasFactory.CreateText(bossRoot, "BossPhaseSub",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 24f), "", Ui3ACanvasFactory.SansMediumFont, 15,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter);

            // 3. Boss 登场篆字水墨名牌
            var npRoot = Ui3ACanvasFactory.CreateRect(hudCanvas.transform, "BossEntranceNameplate",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -220f), new Vector2(1060f, 134f));
            nameplateGroup = npRoot.gameObject.AddComponent<CanvasGroup>();
            nameplateGroup.alpha = 0f;
            nameplateInkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.014f, 0.020f, 0.026f, 0.88f),
                new Color(0.95f, 0.72f, 0.30f, 0.82f), 0f);
            Ui3ACanvasFactory.CreateImage(npRoot, "NameplateInk",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.BrushEdgeSprite, nameplateInkMat);
            nameplateSubText = Ui3ACanvasFactory.CreateText(npRoot, "Sub",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(0f, 30f), "", InkGoldUI.ScrollFont, 21,
                Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleCenter);
            nameplateTitleText = Ui3ACanvasFactory.CreateText(npRoot, "Title",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(0f, 68f), "", InkGoldUI.BrushFont, 58,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);
        }

        void HandleBossEngagedNameplate(string monsterId, Vector3 pos, bool isBoss)
        {
            if (!isBoss || string.IsNullOrEmpty(monsterId)) return;
            if (shownBossNameplates.Contains(monsterId)) return;
            shownBossNameplates.Add(monsterId);

            var def = BestiaryCatalog.Get(monsterId);
            string name = def != null ? def.name : monsterId;
            string title = def != null && !string.IsNullOrEmpty(def.title) ? def.title : "九重天镇关大将";
            if (monsterId == "MON_JULINGSHEN_BOSS") title = "第九重双阙守将";
            else if (monsterId == "MON_UW_GATE_WARDEN" || monsterId == "MON_UNDERWORLD_BOSS") title = "第一幕幽冥鬼门关守将";
            ShowBossNameplate(name, title, phaseCrack: false);
        }

        public void ShowBossNameplate(string bossName, string subtitle, bool phaseCrack)
        {
            bossNameplateTitle = bossName;
            bossNameplateSubtitle = subtitle;
            bossNameplatePhaseCrack = phaseCrack;
            bossNameplateTimer = 2.85f;
            if (nameplateTitleText != null) nameplateTitleText.text = bossNameplateTitle ?? "";
            if (nameplateSubText != null) nameplateSubText.text = bossNameplateSubtitle ?? "";
            if (nameplateInkMat != null)
            {
                nameplateInkMat.SetColor("_EdgeColor", phaseCrack
                    ? new Color(0.96f, 0.38f, 0.14f, 0.92f)
                    : new Color(0.92f, 0.76f, 0.38f, 0.80f));
            }
        }

        void RefreshTargets()
        {
            enemies.Clear();
            var found = FindObjectsOfType<TravelEnemyAI>();
            for (int i = 0; i < found.Length; i++) enemies.Add(found[i]);

            var dmgs = FindObjectsOfType<Damageable>();
            for (int i = 0; i < dmgs.Length; i++)
            {
                dmgs[i].Damaged -= OnAnyDamaged;
                dmgs[i].Damaged += OnAnyDamaged;
            }
        }

        void OnDestroy()
        {
            CombatEventBus.OnEnemyEngaged -= HandleBossEngagedNameplate;
            var dmgs = FindObjectsOfType<Damageable>();
            for (int i = 0; i < dmgs.Length; i++)
                if (dmgs[i] != null) dmgs[i].Damaged -= OnAnyDamaged;

            Ui3ACanvasFactory.SafeDestroyMaterial(ref playerPaperMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref hpBar.mainMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref bossInkBackMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref bossHpBar.mainMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref nameplateInkMat);
        }

        void OnAnyDamaged(DamageInfo info)
        {
            HudImmersionCoordinator.NotifyCombatActivity();
            bool isPlayer = player != null && info.source != player.gameObject;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(info.amount));
            bool isCritStyle = !isPlayer && !info.isDot && (info.heavy || dmg >= 22);

            Color col = isPlayer
                ? (info.isDot ? new Color(1f, 0.56f, 0.24f, 1f) : new Color(1f, 0.38f, 0.32f, 1f))
                : (isCritStyle ? new Color(1f, 0.82f, 0.32f, 1f) : new Color(0.98f, 0.96f, 0.90f, 1f));

            var pop = new Popup
            {
                text = isCritStyle ? ("暴击 " + dmg) : dmg.ToString(),
                world = info.hitPoint + new Vector3(Random.Range(-0.22f, 0.22f), Random.Range(0.10f, 0.35f), 0f),
                born = Time.time,
                duration = info.isDot ? 0.65f : (isCritStyle ? 1.0f : 0.85f),
                color = col,
                size = info.isDot ? 20 : (isCritStyle ? 34 : 24),
                heavy = isCritStyle
            };
            popups.Add(pop);
        }

        static float UpdateGhost(ref float ghost, ref float holdUntil, float current)
        {
            current = Mathf.Clamp01(current);
            if (current > ghost)
            {
                ghost = current;
                holdUntil = 0f;
            }
            else if (current < ghost - 0.004f)
            {
                if (holdUntil <= 0f) holdUntil = Time.time + 0.34f;
                if (Time.time >= holdUntil)
                {
                    ghost = Mathf.MoveTowards(ghost, current, Time.unscaledDeltaTime * 0.42f);
                    if (Mathf.Abs(ghost - current) <= 0.002f) { ghost = current; holdUntil = 0f; }
                }
            }
            return ghost;
        }

        void Update()
        {
            if (Time.time > refreshAt)
            {
                refreshAt = Time.time + 2f;
                RefreshTargets();
                if (cam == null) cam = Camera.main;
            }

            if (bossNameplateTimer > 0f)
                bossNameplateTimer = Mathf.Max(0f, bossNameplateTimer - Time.unscaledDeltaTime);

            UpdateUguiFrame();
        }

        void UpdateUguiFrame()
        {
            if (hudCanvas == null) return;
            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen;
            if (hudCanvas.enabled == hide) hudCanvas.enabled = !hide;
            if (hide) return;

            // 1. 玩家左下三槽（零每帧字符串分配）
            if (player != null && playerStatusGroup != null)
            {
                Progress.EnsureLoaded();
                var focusSys = Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance;
                playerHudAlpha = HudImmersionCoordinator.GetCombatHudAlpha(player, mana, focusSys != null && focusSys.IsCharging);
                playerStatusGroup.alpha = playerHudAlpha;

                float hpPct = player.HealthPercent;
                float lagPct = UpdateGhost(ref hpGhostPct, ref hpGhostHoldUntil, hpPct);
                if (hpBar.mainFill != null) hpBar.mainFill.fillAmount = hpPct;
                if (hpBar.ghostFill != null) hpBar.ghostFill.fillAmount = lagPct;
                Ui3ACanvasFactory.SetGoldCharge(hpBar.mainMat, hpPct < 0.30f ? 0.9f : 0.15f);

                float mpPct = mana != null ? mana.Percent : 1f;
                if (mpBar.mainFill != null) mpBar.mainFill.fillAmount = mpPct;
                if (mpBar.ghostFill != null) mpBar.ghostFill.fillAmount = mpPct;

                int ess = Progress.Essence;
                float expPct = ess / (float)Mathf.Max(1, Progress.EssenceToNext);
                if (expBar.mainFill != null) expBar.mainFill.fillAmount = expPct;
                if (expBar.ghostFill != null) expBar.ghostFill.fillAmount = expPct;

                int curHp = Mathf.CeilToInt(player.Health);
                int maxHp = Mathf.CeilToInt(player.MaxHealth);
                if (curHp != lastHpCur || maxHp != lastHpMax)
                {
                    lastHpCur = curHp;
                    lastHpMax = maxHp;
                    if (hpNumText != null) hpNumText.text = curHp + " / " + maxHp;
                }
                if (ess != lastEssence)
                {
                    lastEssence = ess;
                    if (essenceText != null) essenceText.text = "灵蕴  " + ess;
                }
                if (Progress.Level != lastLevel)
                {
                    lastLevel = Progress.Level;
                    if (levelSealText != null) levelSealText.text = InkGoldUI.ToChineseNumeral(Progress.Level);
                }

                // 葫芦饮酒口数与泡酒物奇效微标（仅变化时更新，零每帧 GC）
                var gourd = Zaomeng.Systems.Combat.GourdBrewSystem.Instance;
                if (gourd != null && gourdText != null)
                {
                    int gc = gourd.CurrentCharges;
                    int gm = gourd.MaxCharges;
                    string wid = gourd.EquippedWine.id;
                    bool pad = InputPromptAdapter.IsGamepadActive;
                    if (gc != lastGourdCur || gm != lastGourdMax || wid != lastGourdWineId || pad != lastGourdPad)
                    {
                        lastGourdCur = gc;
                        lastGourdMax = gm;
                        lastGourdWineId = wid;
                        lastGourdPad = pad;
                        string keyTag = pad ? "(LB)" : "[1/U]";
                        gourdText.text = "葫  " + gc + "/" + gm + " · " + gourd.EquippedWine.name + " " + keyTag;
                        gourdText.color = gc > 0 ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
                        for (int pi = 0; pi < gourdChargePips.Length; pi++)
                        {
                            if (gourdChargePips[pi] == null) continue;
                            bool showPip = pi < gm;
                            if (gourdChargePips[pi].gameObject.activeSelf != showPip)
                                gourdChargePips[pi].gameObject.SetActive(showPip);
                            if (showPip)
                                gourdChargePips[pi].color = pi < gc
                                    ? Ui3ACanvasFactory.WarmGoldAccent
                                    : new Color(0.55f, 0.52f, 0.46f, 0.28f);
                        }
                    }
                    string buff = gourd.GetActiveBuffHudBadge();
                    if (buff != lastGourdBuff)
                    {
                        lastGourdBuff = buff;
                        if (gourdBuffText != null)
                            gourdBuffText.text = string.IsNullOrEmpty(buff) ? string.Empty : ("· " + buff);
                    }
                }
            }

            // 2. 顶部统一史诗 Boss 血条（优先读取已入战的 MythEnemyBase 巨灵神/秘境 Boss，其次旧 TravelEnemyAI Boss）
            UpdateUnifiedBossBarUgui();

            // 3. Boss 登场名牌
            if (nameplateGroup != null)
            {
                if (bossNameplateTimer <= 0.01f || string.IsNullOrEmpty(bossNameplateTitle))
                {
                    if (nameplateGroup.alpha > 0.001f) nameplateGroup.alpha = 0f;
                }
                else
                {
                    float elapsed = 2.85f - bossNameplateTimer;
                    float fadeIn = Mathf.Clamp01(elapsed / 0.42f);
                    float fadeOut = Mathf.Clamp01(bossNameplateTimer / 0.70f);
                    float a = fadeIn * fadeOut;
                    nameplateGroup.alpha = a;
                    Ui3ACanvasFactory.SetInkProgress(nameplateInkMat, Mathf.Min(fadeIn, fadeOut));
                }
            }
        }

        void UpdateUnifiedBossBarUgui()
        {
            if (bossBarGroup == null) return;

            MythEnemyBase mythBoss = null;
            var activeMyth = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < activeMyth.Count; i++)
            {
                var m = activeMyth[i];
                if (m != null && !m.IsDead && m.IsEngaged && (m.IsBoss || m.IsMiniBoss) && m.Health != null && m.Health.IsAlive)
                {
                    mythBoss = m;
                    if (m.IsBoss) break;
                }
            }

            if (mythBoss != null)
            {
                bossBarAlpha = Mathf.MoveTowards(bossBarAlpha, 1f, Time.unscaledDeltaTime * 3.0f);
                bossBarGroup.alpha = bossBarAlpha;

                float hpPct = mythBoss.Health.HealthPercent;
                float lagPct = UpdateGhost(ref bossGhostPct, ref bossGhostHoldUntil, hpPct);
                if (bossHpBar.mainFill != null) bossHpBar.mainFill.fillAmount = hpPct;
                if (bossHpBar.ghostFill != null) bossHpBar.ghostFill.fillAmount = lagPct;
                Ui3ACanvasFactory.SetGoldCharge(bossHpBar.mainMat, mythBoss.BossPhase >= 2 ? 0.85f : 0.25f);

                float posture = mythBoss.IsStaggered ? 1f : mythBoss.PosturePercent;
                if (bossPostureRoot != null) bossPostureRoot.gameObject.SetActive(posture > 0.005f);
                if (bossPostureFill != null)
                {
                    bossPostureFill.fillAmount = posture;
                    bossPostureFill.color = mythBoss.IsStaggered
                        ? new Color(1.0f, 0.78f, 0.24f, 1f)
                        : Color.Lerp(new Color(0.84f, 0.78f, 0.62f, 0.88f), new Color(0.98f, 0.56f, 0.16f, 0.98f), posture);
                }

                bool isUnderworldBoss = !string.IsNullOrEmpty(mythBoss.monsterId)
                    && (mythBoss.monsterId == "MON_UW_GATE_WARDEN" || mythBoss.monsterId == "MON_UNDERWORLD_BOSS");
                string titleStr = string.IsNullOrEmpty(mythBoss.Title) ? mythBoss.DisplayName : (mythBoss.Title + " · " + mythBoss.DisplayName);
                if (titleStr != lastBossTitleStr)
                {
                    lastBossTitleStr = titleStr;
                    if (bossTitleText != null) bossTitleText.text = titleStr;
                    if (bossSealGlyph != null) bossSealGlyph.text = isUnderworldBoss ? "判" : (mythBoss.IsBoss ? "将" : "妖");
                }

                string subStr;
                if (mythBoss.IsStaggered)
                    subStr = $"「 架势崩碎 · 近身按 {InputPromptAdapter.GetGlyph(GamePromptAction.InteractOrExecute)} 处决！ 」";
                else if (isUnderworldBoss)
                    subStr = mythBoss.BossPhase >= 2 ? "「 二阶段 · 幽冥锁魂狱 」" : "「 一阶段 · 鬼门判官威 」";
                else if (mythBoss.IsBoss)
                    subStr = mythBoss.BossPhase >= 2 ? "「 二阶段 · 开山镇岳 」" : "「 一阶段 · 宣花镇门 」";
                else
                    subStr = "「 昆仑秘境异兽 」";

                if (subStr != lastBossSubStr)
                {
                    lastBossSubStr = subStr;
                    if (bossSubText != null) bossSubText.text = subStr;
                }
                return;
            }

            // 次级兜底：旧 TravelEnemyAI Boss
            TravelEnemyAI legacyBoss = null;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].isBoss && enemies[i].Health != null && enemies[i].Health.IsAlive)
                {
                    legacyBoss = enemies[i];
                    break;
                }
            }

            if (legacyBoss == null)
            {
                bossBarAlpha = Mathf.MoveTowards(bossBarAlpha, 0f, Time.unscaledDeltaTime * 3.0f);
                bossBarGroup.alpha = bossBarAlpha;
                if (bossBarAlpha <= 0.001f) { bossGhostPct = 1f; bossGhostHoldUntil = 0f; }
                return;
            }

            Vector3 pPos = cachedPlayerTf != null ? cachedPlayerTf.position : Vector3.zero;
            float dist = Vector3.Distance(pPos, legacyBoss.transform.position);
            bool show = bossBarAlpha > 0.01f ? dist <= bossHideRange : dist <= bossShowRange;
            bossBarAlpha = Mathf.MoveTowards(bossBarAlpha, show ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            bossBarGroup.alpha = bossBarAlpha;
            if (bossBarAlpha <= 0.01f) return;

            float lPct = legacyBoss.Health.HealthPercent;
            float lLag = UpdateGhost(ref bossGhostPct, ref bossGhostHoldUntil, lPct);
            if (bossHpBar.mainFill != null) bossHpBar.mainFill.fillAmount = lPct;
            if (bossHpBar.ghostFill != null) bossHpBar.ghostFill.fillAmount = lLag;
            if (bossPostureRoot != null) bossPostureRoot.gameObject.SetActive(false);

            string lTitle = "天庭镇门先锋 · " + legacyBoss.ResolvedDisplayName;
            if (lTitle != lastBossTitleStr)
            {
                lastBossTitleStr = lTitle;
                if (bossTitleText != null) bossTitleText.text = lTitle;
                if (bossSealGlyph != null) bossSealGlyph.text = "将";
            }
            string lSub = legacyBoss.phase >= 3 ? "「 决战金顶 · 破境迎敌 」" : $"「 第 {InkGoldUI.ToChineseNumeral(legacyBoss.phase)} 阶段 · 宣花镇门 」";
            if (lSub != lastBossSubStr)
            {
                lastBossSubStr = lSub;
                if (bossSubText != null) bossSubText.text = lSub;
            }
        }

        void OnGUI()
        {
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;
            if (cam == null) cam = Camera.main;

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.58f, 2f);

            // 世界空间小怪血条与暴击飘字始终渲染
            DrawEnemyBars(scale);
            DrawPopups(scale);

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                // 状态药效胶囊（若当前有中毒/灼烧等状态）仍精简绘制在玩家槽上方
                if (player != null && playerHudAlpha > 0.05f)
                {
                    float s = InkGoldUI.FitScale;
                    DrawPlayerStatuses(s, 94f * s, Screen.height - 134f * s);
                }
                return;
            }

            DrawBossBarLegacy(scale);
            DrawBossEntranceNameplateLegacy(scale);
            DrawPlayerStatusLegacy(scale);
        }

        void DrawBossEntranceNameplateLegacy(float s)
        {
            if (bossNameplateTimer <= 0.01f || string.IsNullOrEmpty(bossNameplateTitle)) return;
            float elapsed = 2.85f - bossNameplateTimer;
            float a = Mathf.Clamp01(elapsed / 0.42f) * Mathf.Clamp01(bossNameplateTimer / 0.70f);
            if (a <= 0.01f) return;

            float fs = InkGoldUI.FitScale;
            float sw = Screen.width;
            float by = Screen.height * 0.22f;
            InkGoldUI.DrawText(new Rect(0f, by + 40f * fs, sw, 56f * fs), bossNameplateTitle,
                InkGoldUI.BrushFont, Mathf.RoundToInt(46f * fs), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal, true, a);
        }

        void DrawPlayerStatusLegacy(float s)
        {
            if (!player) return;
            Progress.EnsureLoaded();
            s = InkGoldUI.FitScale;
            float x = 44f * s, y = Screen.height - 96f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(x, y - 2f * s, 38f * s, 38f * s), InkGoldUI.ToChineseNumeral(Progress.Level), 0.94f);
            float bx = x + 50f * s;
            InkGoldUI.DrawSleekBar(new Rect(bx, y + 1f * s, 280f * s, 8f * s), player.HealthPercent, hpGhostPct,
                new Color(0.50f, 0.14f, 0.11f, 0.96f), new Color(0.74f, 0.23f, 0.18f, 0.98f), new Color(0.62f, 0.54f, 0.38f, 0.44f));
            DrawPlayerStatuses(s, bx, y - 32f * s);
        }

        void DrawPlayerStatuses(float s, float startX, float y)
        {
            var rs = player != null ? player.GetComponent<RealmStatus>() : null;
            if (rs == null || rs.Count == 0) return;

            float cx = startX;
            float pillH = 26f * s;
            foreach (var st in rs.All)
            {
                if (st == null || st.remaining <= 0f) continue;
                string label = RealmStatus.GetDisplayName(st.type)
                             + (st.stacks > 1 ? $"×{st.stacks}" : "")
                             + $" {st.remaining:0.0}s";
                float pillW = (st.stacks > 1 ? 106f : 94f) * s;
                Rect r = new Rect(cx, y, pillW, pillH);

                Color elem = RealmStatus.GetDisplayColor(st.type);
                Color old = GUI.color;
                GUI.color = new Color(0.06f, 0.05f, 0.05f, 0.88f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                float bw = Mathf.Max(1.5f, 1.8f * s);
                GUI.color = new Color(elem.r, elem.g, elem.b, 0.85f);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, bw), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, r.yMax - bw, r.width, bw), Texture2D.whiteTexture);
                GUI.color = old;

                InkGoldUI.DrawText(r, label, InkGoldUI.SansFont, Mathf.RoundToInt(12.5f * s),
                                   elem, TextAnchor.MiddleCenter, FontStyle.Bold, true);
                cx += pillW + 8f * s;
            }
        }

        void DrawEnemyBars(float s)
        {
            if (cam == null) return;
            float w = 100f * s, h = 15f * s;

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.Health == null || !e.Health.IsAlive || e.isBoss) continue;

                Vector3 sp = cam.WorldToScreenPoint(e.transform.position + Vector3.up * 2.15f);
                if (sp.z <= 0.05f) continue;
                float dist = Vector3.Distance(cam.transform.position, e.transform.position);
                if (dist > 30f) continue;

                float alpha = Mathf.Clamp01(1f - Mathf.InverseLerp(22f, 30f, dist));
                float x = sp.x - w * 0.5f;
                float y = Screen.height - sp.y;
                float pct = e.Health.HealthPercent;

                int id = e.GetInstanceID();
                if (!enemyGhosts.TryGetValue(id, out var gs))
                    gs = new GhostState { pct = pct, holdUntil = 0f };
                float ghost = UpdateGhost(ref gs.pct, ref gs.holdUntil, pct);
                enemyGhosts[id] = gs;

                Rect br = new Rect(x, y, w, h);
                InkGoldUI.DrawTex(br, InkGoldUI.Tex("enemy_bar_bg"), alpha);
                if (ghost > pct + 0.005f)
                    InkGoldUI.DrawClippedFillRange(br, InkGoldUI.Tex("enemy_bar_ghost"), 0.04f, 0.96f, ghost, alpha);
                InkGoldUI.DrawClippedFillRange(br, InkGoldUI.Tex("enemy_bar_fill"), 0.04f, 0.96f, pct, alpha);
                InkGoldUI.DrawTex(br, InkGoldUI.Tex("enemy_bar_frame"), alpha);

                string enemyName = e.ResolvedDisplayName;
                if (!string.IsNullOrEmpty(enemyName))
                {
                    InkGoldUI.DrawText(new Rect(x - 30f * s, y - 18f * s, w + 60f * s, 18f * s),
                                       enemyName, InkGoldUI.KaiFont, Mathf.RoundToInt(14f * s),
                                       InkGoldUI.Ivory, TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
                }
            }
        }

        void DrawBossBarLegacy(float s)
        {
            if (bossBarAlpha <= 0.01f) return;
            float fs = InkGoldUI.FitScale;
            float w = Mathf.Min(Screen.width * 0.52f, 640f * fs);
            float x = (Screen.width - w) * 0.5f;
            float y = 20f * fs;
            InkGoldUI.DrawText(new Rect(x, y, w, 34f * fs), lastBossTitleStr,
                               InkGoldUI.BrushFont, Mathf.RoundToInt(29f * fs), InkGoldUI.GoldBright,
                               TextAnchor.MiddleCenter, FontStyle.Normal, true, bossBarAlpha);
        }

        void DrawPopups(float s)
        {
            if (cam == null) return;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                float age = Time.time - p.born;
                if (age > p.duration) { popups.RemoveAt(i); continue; }

                Vector3 sp = cam.WorldToScreenPoint(p.world);
                if (sp.z <= 0.05f) continue;

                float k = age / p.duration;
                float alpha = k < 0.62f ? 1f : 1f - (k - 0.62f) / 0.38f;
                float popScale = p.heavy && k < 0.16f ? Mathf.Lerp(1.32f, 1.0f, k / 0.16f) : 1.0f;
                float rise = k * 74f * s;
                float x = sp.x;
                float y = Screen.height - sp.y - rise;

                int fontSize = Mathf.RoundToInt(p.size * s * popScale);
                InkGoldUI.DrawText(new Rect(x - 110f * s, y - 26f * s, 220f * s, 52f * s), p.text,
                                   InkGoldUI.SansFont, fontSize, p.color, TextAnchor.MiddleCenter, FontStyle.Bold, true, alpha);
            }
        }
    }
}
