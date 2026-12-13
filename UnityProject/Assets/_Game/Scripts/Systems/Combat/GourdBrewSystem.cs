using System;
using UnityEngine;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 《忆西游》黑神话式「葫芦调酒 / 泡酒物」运行时核心系统（全 0-GC Update · 存档持久化）：
    /// - 随时饮酒回血（PC 按 [1] 或 [U]；手柄短按 [LB]），土地庙调息 / 复活 / F7 回满自动斟满；
    /// - 支持 4 款名酒 + 2 枚自选奇珍泡酒物实时叠加生效（霸体减伤 / 暴击斗意 / 涌泉回法 / 紫芝缓回 / 驱散抗煞 / 移速轻身）。
    /// </summary>
    public sealed class GourdBrewSystem : MonoBehaviour
    {
        const string FlagWine = "GOURD_BREW_WINE";
        const string FlagSoak0 = "GOURD_BREW_SOAK_0";
        const string FlagSoak1 = "GOURD_BREW_SOAK_1";

        public static GourdBrewSystem Instance { get; private set; }
        public static event Action BrewConfigChanged;
        public static event Action GourdDrunk;

        // 零 GC 全局静态实时增益读数（供 TravelCombat / TravelController / StaffFocusStanceSystem 直接读取）
        public static float ActiveAttackMultiplier => Instance != null && Time.time < Instance.dragonAtkUntil ? (1f + Instance.dragonAtkPct) : 1f;
        public static float ActiveCritBonus => Instance != null && Time.time < Instance.tigerCritUntil ? 0.18f : 0f;
        public static float ActiveMoveSpeedMultiplier => Instance != null && Time.time < Instance.craneSpeedUntil ? 1.16f : 1f;
        public static float ActiveDodgeStaminaMultiplier => Instance != null && Time.time < Instance.craneSpeedUntil ? 0.50f : 1f;
        public static bool IsDrinkingNow => Instance != null && Instance.IsDrinking;

        const float DrinkAnimDuration = 1.05f;
        float drinkAnimElapsed = 99f;
        Color lastDrinkTint = new Color(0.92f, 0.78f, 0.42f, 1f);

        public bool IsDrinking => drinkAnimElapsed < DrinkAnimDuration;
        public float DrinkProgress01 => Mathf.Clamp01(drinkAnimElapsed / DrinkAnimDuration);
        public Color ActiveDrinkTint => lastDrinkTint;

        public void CancelDrinkAnimation()
        {
            drinkAnimElapsed = DrinkAnimDuration + 1f;
        }

        Damageable playerHealth;
        ManaPool playerMana;
        RealmStatus realmStatus;
        bool hasQuickTourInScene;

        string equippedWineId = GourdBrewCatalog.WineCoconut;
        readonly string[] equippedSoakIds = { GourdBrewCatalog.SoakIronNeedle, GourdBrewCatalog.SoakTigerRelic };

        int currentCharges = 5;
        float nextDrinkReadyAt = -99f;
        float drinkFlashTimer;
        float drinkBufferTimer;
        const float DrinkBufferDuration = 0.16f;

        // 各类泡酒物计时器
        float superArmorUntil = -99f;
        float lotusResistUntil = -99f;
        float turtleManaUntil = -99f;
        float tigerCritUntil = -99f;
        float lingzhiHotUntil = -99f;
        float craneSpeedUntil = -99f;
        float dragonAtkUntil = -99f;
        float dragonAtkPct;

        // 手柄 LB 短按检测（与 LT/LB 技能组合键零冲突）
        float lbDownTime = -99f;
        bool lbChordUsed;

        public GourdWineDef EquippedWine => GourdBrewCatalog.GetWine(equippedWineId);
        public int CurrentCharges => currentCharges;
        public int MaxCharges => EquippedWine.maxCharges;
        public float DrinkFlash01 => Mathf.Clamp01(drinkFlashTimer / 0.55f);
        public string GetSoakId(int slot) => (slot >= 0 && slot < equippedSoakIds.Length) ? equippedSoakIds[slot] : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            BrewConfigChanged = null;
            GourdDrunk = null;
        }

        void Awake()
        {
            Instance = this;
            playerHealth = GetComponent<Damageable>();
            playerMana = GetComponent<ManaPool>();
            realmStatus = GetComponent<RealmStatus>();
            hasQuickTourInScene = FindObjectOfType<Zaomeng.Realms.NineHeavenQuickTour>() != null;
            LoadFromSave();
            currentCharges = MaxCharges;
        }

        void OnEnable()
        {
            Instance = this;
        }

        void OnDisable()
        {
            ClearAppliedDamageModifiers();
        }

        void OnDestroy()
        {
            ClearAppliedDamageModifiers();
            if (Instance == this) Instance = null;
        }

        void ClearAppliedDamageModifiers()
        {
            if (playerHealth != null)
            {
                playerHealth.ExternalDamageTakenMultiplier = 1f;
                playerHealth.HasSuperArmor = false;
            }
        }

        public void LoadFromSave()
        {
            string savedWine = UnifiedSaveManager.GetWorldFlag(FlagWine);
            if (!string.IsNullOrEmpty(savedWine))
                equippedWineId = GourdBrewCatalog.GetWine(savedWine).id;

            string s0 = UnifiedSaveManager.GetWorldFlag(FlagSoak0);
            string s1 = UnifiedSaveManager.GetWorldFlag(FlagSoak1);
            if (!string.IsNullOrEmpty(s0) || !string.IsNullOrEmpty(s1))
            {
                equippedSoakIds[0] = s0 == "NONE" ? string.Empty : (GourdBrewCatalog.GetSoak(s0) != null ? s0 : string.Empty);
                equippedSoakIds[1] = s1 == "NONE" ? string.Empty : (GourdBrewCatalog.GetSoak(s1) != null ? s1 : string.Empty);
            }
        }

        void PersistConfig()
        {
            UnifiedSaveManager.SetWorldFlag(FlagWine, equippedWineId);
            UnifiedSaveManager.SetWorldFlag(FlagSoak0, string.IsNullOrEmpty(equippedSoakIds[0]) ? "NONE" : equippedSoakIds[0]);
            UnifiedSaveManager.SetWorldFlag(FlagSoak1, string.IsNullOrEmpty(equippedSoakIds[1]) ? "NONE" : equippedSoakIds[1]);
            BrewConfigChanged?.Invoke();
        }

        public void EquipWine(string wineId)
        {
            var def = GourdBrewCatalog.GetWine(wineId);
            equippedWineId = def.id;
            currentCharges = def.maxCharges;
            PersistConfig();
            Sfx.UiEquipClink();
        }

        public bool IsSoakEquipped(string soakId)
        {
            if (string.IsNullOrEmpty(soakId)) return false;
            return equippedSoakIds[0] == soakId || equippedSoakIds[1] == soakId;
        }

        /// <summary>切换某枚泡酒物的浸泡状态（若已装入则取出；若未装入则放入空槽或替换第 2 槽）。</summary>
        public bool ToggleSoak(string soakId)
        {
            if (GourdBrewCatalog.GetSoak(soakId) == null) return false;
            for (int i = 0; i < equippedSoakIds.Length; i++)
            {
                if (equippedSoakIds[i] == soakId)
                {
                    equippedSoakIds[i] = string.Empty;
                    PersistConfig();
                    Sfx.UiClick();
                    return false;
                }
            }

            if (string.IsNullOrEmpty(equippedSoakIds[0]))
                equippedSoakIds[0] = soakId;
            else if (string.IsNullOrEmpty(equippedSoakIds[1]))
                equippedSoakIds[1] = soakId;
            else
            {
                equippedSoakIds[0] = equippedSoakIds[1];
                equippedSoakIds[1] = soakId;
            }
            PersistConfig();
            Sfx.UiEquipClink();
            return true;
        }

        public void RefillCharges(bool silent = false)
        {
            currentCharges = MaxCharges;
            if (!silent)
                Toast.Show($"葫芦已斟满（{EquippedWine.name} · {currentCharges}/{MaxCharges} 口）", 1.6f);
        }

        public string BuildConfigSummaryLine()
        {
            var w = EquippedWine;
            var s0 = GourdBrewCatalog.GetSoak(equippedSoakIds[0]);
            var s1 = GourdBrewCatalog.GetSoak(equippedSoakIds[1]);
            string soaksStr = (s0 != null && s1 != null)
                ? (s0.name + " + " + s1.name)
                : (s0 != null ? s0.name : (s1 != null ? s1.name : "未泡入奇珍"));
            return $"仙酿：{w.name}（{w.maxCharges} 口 · 即回 {Mathf.RoundToInt(w.healPercent * 100f)}% 血）   |   泡酒物：{soaksStr}";
        }

        public bool HasAnyActiveBuff()
        {
            float now = Time.time;
            return now < superArmorUntil || now < lotusResistUntil || now < turtleManaUntil
                || now < tigerCritUntil || now < lingzhiHotUntil || now < craneSpeedUntil || now < dragonAtkUntil;
        }

        public string GetActiveBuffHudBadge()
        {
            float now = Time.time;
            if (now < superArmorUntil) return "霸体护身";
            if (now < dragonAtkUntil) return "龙膏+18%伤";
            if (now < tigerCritUntil) return "虎舍利+暴";
            if (now < lingzhiHotUntil) return "紫芝缓回";
            if (now < lotusResistUntil) return "冰莲抗煞";
            if (now < craneSpeedUntil) return "鹤羽轻身";
            if (now < turtleManaUntil) return "龟泪涌法";
            return string.Empty;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (drinkAnimElapsed < DrinkAnimDuration)
                drinkAnimElapsed += dt;
            if (drinkFlashTimer > 0f)
                drinkFlashTimer = Mathf.Max(0f, drinkFlashTimer - Time.unscaledDeltaTime);

            TickActiveBuffEffects(dt);

            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
                return;
            if (CloudSomersaultController.Instance != null && CloudSomersaultController.Instance.IsFlying)
            {
                CancelDrinkAnimation();
                return;
            }

            // 检测 PC 按键（U 或 无 QuickTour 时的 1 键）与手柄 LB 短按饮酒（附 0.16s 预输入缓冲，收招末段零吞键）
            bool padDrinkTap = PollGamepadLbQuickTap();
            bool pcDrinkDown = Input.GetKeyDown(KeyCode.U)
                || (!hasQuickTourInScene && Input.GetKeyDown(KeyCode.Alpha1) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt));

            if (pcDrinkDown || padDrinkTap)
                drinkBufferTimer = DrinkBufferDuration;
            else if (drinkBufferTimer > 0f)
                drinkBufferTimer = Mathf.Max(0f, drinkBufferTimer - Time.unscaledDeltaTime);

            if (drinkBufferTimer > 0f && TryDrinkGourd())
                drinkBufferTimer = 0f;
        }

        bool PollGamepadLbQuickTap()
        {
            if (Input.GetKeyDown(KeyCode.JoystickButton4))
            {
                lbDownTime = Time.unscaledTime;
                lbChordUsed = false;
            }
            if (Input.GetKey(KeyCode.JoystickButton4))
            {
                if (Input.GetKey(KeyCode.JoystickButton0) || Input.GetKey(KeyCode.JoystickButton1)
                    || Input.GetKey(KeyCode.JoystickButton2) || Input.GetKey(KeyCode.JoystickButton3)
                    || Input.GetKey(KeyCode.JoystickButton5))
                {
                    lbChordUsed = true;
                }
            }
            if (Input.GetKeyUp(KeyCode.JoystickButton4))
            {
                float held = Time.unscaledTime - lbDownTime;
                lbDownTime = -99f;
                if (!lbChordUsed && held <= 0.28f)
                    return true;
            }
            return false;
        }

        void TickActiveBuffEffects(float dt)
        {
            float now = Time.time;
            if (playerHealth != null)
            {
                bool armor = now < superArmorUntil;
                bool resist = now < lotusResistUntil;
                playerHealth.HasSuperArmor = armor;
                float dr = 1f;
                if (armor) dr *= 0.65f;
                if (resist) dr *= 0.70f;
                playerHealth.ExternalDamageTakenMultiplier = dr;

                if (now < lingzhiHotUntil && playerHealth.IsAlive && playerHealth.Health < playerHealth.MaxHealth)
                    playerHealth.Heal(playerHealth.MaxHealth * 0.035f * dt);
            }

            if (now < turtleManaUntil && playerMana != null)
                playerMana.Restore(7.5f * dt);
        }

        public bool TryDrinkGourd()
        {
            if (Time.time < nextDrinkReadyAt) return false;
            if (playerHealth == null || !playerHealth.IsAlive) return false;

            if (currentCharges <= 0)
            {
                Sfx.UiError();
                Toast.Show("葫芦已饮尽（前往星官云台调息即可斟满）", 1.5f);
                return false;
            }

            var wine = EquippedWine;
            currentCharges = Mathf.Max(0, currentCharges - 1);
            nextDrinkReadyAt = Time.time + 0.95f;
            drinkFlashTimer = 0.55f;
            drinkAnimElapsed = 0f;
            lastDrinkTint = wine.accentColor;

            // 1. 仙酿主体回血 / 回蓝 / 攻击增益
            float healAmt = playerHealth.MaxHealth * wine.healPercent;
            playerHealth.Heal(healAmt);
            if (wine.flatManaRestore > 0f && playerMana != null)
                playerMana.Restore(wine.flatManaRestore);
            if (wine.attackBonusPct > 0f && wine.attackBonusDuration > 0f)
            {
                dragonAtkPct = wine.attackBonusPct;
                dragonAtkUntil = Time.time + wine.attackBonusDuration;
            }

            // 2. 结算两枚泡酒物奇效
            string perkNote = string.Empty;
            for (int i = 0; i < equippedSoakIds.Length; i++)
            {
                string sid = equippedSoakIds[i];
                if (string.IsNullOrEmpty(sid)) continue;
                switch (sid)
                {
                    case GourdBrewCatalog.SoakIronNeedle:
                        superArmorUntil = Time.time + 4.0f;
                        perkNote = AppendPerk(perkNote, "铁骨霸体");
                        break;
                    case GourdBrewCatalog.SoakTurtleTear:
                        if (playerMana != null) playerMana.Restore(22f);
                        turtleManaUntil = Time.time + 6.0f;
                        perkNote = AppendPerk(perkNote, "龟泪回法");
                        break;
                    case GourdBrewCatalog.SoakTigerRelic:
                        StaffFocusStanceSystem.Instance?.AddFocus(55f, silent: true);
                        tigerCritUntil = Time.time + 10.0f;
                        perkNote = AppendPerk(perkNote, "虎舍利+斗意暴击");
                        break;
                    case GourdBrewCatalog.SoakLingzhi:
                        lingzhiHotUntil = Time.time + 6.0f;
                        perkNote = AppendPerk(perkNote, "紫芝缓回");
                        break;
                    case GourdBrewCatalog.SoakJadeLotus:
                        if (realmStatus != null) realmStatus.Clear();
                        lotusResistUntil = Time.time + 10.0f;
                        perkNote = AppendPerk(perkNote, "冰莲清煞抗伤");
                        break;
                    case GourdBrewCatalog.SoakCraneFeather:
                        craneSpeedUntil = Time.time + 8.0f;
                        perkNote = AppendPerk(perkNote, "鹤羽轻身");
                        break;
                }
            }

            // 3. 拔塞饮酒音效（优先会话 D V21 SFX_Gourd_Drink）+ V16 饮酒呼气声 + 手柄舒缓震动 + 暖金回气特效
            if (!Sfx.PlayCombat3ACue(Sfx.C3aGourdDrink, 0.80f))
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_Gourd_UncorkSuck", 0.78f, 1.04f);
            WukongVoiceController.PlayCombat3AShout("v16_gourd_exhale", null, 0, 0.82f);
            GamepadHapticsDirector.PulseGourdSip();
            CombatTelemetryHUD.SpawnHealNumber(transform.position + Vector3.up * 1.65f, healAmt);
            SpawnDrinkAuraBurst(transform.position + Vector3.up * 1.05f, wine.accentColor);
            HudImmersionCoordinator.NotifyCombatActivity();
            GourdDrunk?.Invoke();
            AchievementTracker.UnlockCombatMastery(AchievementTracker.AchGourdConnoisseur, "仙酿泡珍", "于战阵中饮下调配泡酒物的仙酿葫芦", 50);

            string msg = string.IsNullOrEmpty(perkNote)
                ? $"饮下 {wine.name}（余 {currentCharges}/{MaxCharges} 口 · 气血 +{Mathf.RoundToInt(healAmt)}）"
                : $"饮下 {wine.name}（余 {currentCharges}/{MaxCharges} 口 · {perkNote}）";
            Toast.Show(msg, 1.85f);
            return true;
        }

        static string AppendPerk(string cur, string add)
        {
            return string.IsNullOrEmpty(cur) ? add : (cur + " / " + add);
        }

        static void SpawnDrinkAuraBurst(Vector3 pos, Color tint)
        {
            var go = new GameObject("VFX3A_GourdDrinkAura");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.65f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.34f);
            main.gravityModifier = -0.35f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(tint.r, tint.g, tint.b, 0.88f),
                new Color(1.0f, 0.94f, 0.72f, 0.75f));
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.65f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(tint, 0f), new GradientColorKey(new Color(1f, 0.96f, 0.80f), 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader shd = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shd);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            pr.sharedMaterial = m;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var cleanup = go.AddComponent<HairPoofCleanup>();
            cleanup.matToDestroy = m;
            ps.Emit(22);
            Destroy(go, 0.95f);
        }
    }
}
