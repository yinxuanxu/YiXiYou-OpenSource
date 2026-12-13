using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Abilities
{
    /// <summary>
    /// 经典西游神通 · 火眼金睛（写实 3A 升级版，默认按键 X）：
    /// - 激活期间启用 URP 瞬态暗角压沉对比 Volume + 角色额前极克制暗金瞳焰点光（彻底淘汰廉价亮黄四角光斑）；
    /// - 令 45m 内隐藏石缝（含 T3 建木虚空石缝 Z3_A05_ThornHollow《九门断史》伏笔点）、天书残页、导雷桩、秘境异兽与妖魔破绽泛起古金篆纹脉动。
    /// </summary>
    public sealed class FieryEyesAbility : MonoBehaviour
    {
        [Header("按键与参数（X 键与全项目零冲突）")]
        public KeyCode toggleKey = KeyCode.X;
        public float duration = 9.0f;
        public float cooldown = 13.0f;
        public float manaCost = 14f;
        public float senseRadius = 45f;

        public static FieryEyesAbility Instance { get; private set; }
        public static event Action<bool> FieryEyesToggled;

        public bool IsActive => activeUntil > Time.time;
        public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
        public float EffectiveSenseRadius => senseRadius + SpellTalentCatalog.Rank(SpellTalentId.EyeSight) * 12f;
        public float ActiveDamageBonusMultiplier => IsActive ? (1f + SpellTalentCatalog.Rank(SpellTalentId.EyeBane) * 0.08f) : 1f;

        float activeUntil;
        float readyAt = -99f;
        float visualAlpha;
        ManaPool playerMana;
        Damageable playerHealth;

        // 写实 3A URP 视觉暗角压沉对比 + 额前暗金瞳焰微光
        Volume sightVolume;
        VolumeProfile sightProfile;
        Light pupilLight;

        CollectibleInteractable[] cachedCollectibles;
        MechanismInteractable[] cachedMechanisms;
        HittableWorldProp[] cachedHittables;
        float nextScanAt;

        // V3.1 火眼破妄透视标记 UGUI 复用池（16 槽，零 OnGUI）
        const int MaxSenseTags = 16;
        Canvas senseCanvas;
        CanvasGroup senseGroup;
        RectTransform senseCanvasRt;
        readonly RectTransform[] senseTagRts = new RectTransform[MaxSenseTags];
        readonly Image[] senseTagBars = new Image[MaxSenseTags];
        readonly Text[] senseTagTxts = new Text[MaxSenseTags];
        readonly CanvasGroup[] senseTagGroups = new CanvasGroup[MaxSenseTags];
        Camera cachedSenseCam;
        int senseUsedCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            FieryEyesToggled = null;
        }

        void Awake()
        {
            Instance = this;
            playerMana = GetComponent<ManaPool>();
            playerHealth = GetComponent<Damageable>();
            SetupUrpSightVolume();
            if (!Application.isBatchMode) EnsureSenseUgui();
        }

        void EnsureSenseUgui()
        {
            if (senseCanvas != null) return;
            senseCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_FieryEyesSenseCanvas",
                Ui3ACanvasFactory.SortHudBase + 3, interactive: false, out senseGroup);
            senseCanvasRt = senseCanvas.GetComponent<RectTransform>();
            senseCanvas.enabled = false;

            for (int i = 0; i < MaxSenseTags; i++)
            {
                var bg = Ui3ACanvasFactory.CreateImage(senseCanvas.transform, "SenseTag_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(210f, 26f), Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
                senseTagBars[i] = Ui3ACanvasFactory.CreateImage(bg.transform, "Bar",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1.5f), Ui3ACanvasFactory.WarmGoldAccent);
                senseTagTxts[i] = Ui3ACanvasFactory.CreateText(bg.transform, "Txt",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-12f, 0f), "",
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
                senseTagGroups[i] = bg.gameObject.AddComponent<CanvasGroup>();
                senseTagRts[i] = bg.rectTransform;
                bg.gameObject.SetActive(false);
            }
        }

        void LateUpdate()
        {
            UpdateSenseTagsUgui();
        }

        void UpdateSenseTagsUgui()
        {
            if (senseCanvas == null) return;
            bool show = !Ui3ACanvasFactory.UseLegacyOnGuiFallback && visualAlpha > 0.02f
                     && !HudImmersionCoordinator.ShouldHideAllHud && !InkGoldUI.IsAnyModalOpen;
            if (senseCanvas.enabled != show) senseCanvas.enabled = show;
            if (!show) return;

            if (cachedSenseCam == null || !cachedSenseCam.isActiveAndEnabled)
                cachedSenseCam = Camera.main;
            if (cachedSenseCam == null) return;

            senseUsedCount = 0;
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 4.5f);

            if (cachedCollectibles != null)
            {
                for (int i = 0; i < cachedCollectibles.Length && senseUsedCount < MaxSenseTags; i++)
                {
                    var c = cachedCollectibles[i];
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    PlaceSenseTagUgui(c.transform.position + Vector3.up * 0.9f, c.DisplayName, Ui3ACanvasFactory.WarmGoldAccent, pulse);
                }
            }
            if (cachedMechanisms != null)
            {
                for (int i = 0; i < cachedMechanisms.Length && senseUsedCount < MaxSenseTags; i++)
                {
                    var m = cachedMechanisms[i];
                    if (m == null || !m.gameObject.activeInHierarchy || m.IsActivated) continue;
                    PlaceSenseTagUgui(m.transform.position + Vector3.up * 1.4f, m.DisplayName, Ui3ACanvasFactory.SoftWhite, pulse);
                }
            }
            if (senseUsedCount < MaxSenseTags && WorldAnchorRegistry.TryGetPosition("Z3_A05_ThornHollow", out Vector3 hollowPos))
                PlaceSenseTagUgui(hollowPos + Vector3.up * 1.6f, "建木虚空石缝", Ui3ACanvasFactory.WarmGoldAccent, pulse);

            var enemies = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count && senseUsedCount < MaxSenseTags; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                string weak = e.Def != null && !string.IsNullOrEmpty(e.Def.weakness) ? e.Def.weakness : "重击破防";
                PlaceSenseTagUgui(e.transform.position + Vector3.up * (e.healthBarHeight + 0.65f), weak, Ui3ACanvasFactory.CinnabarAccent, pulse);
            }

            for (int i = senseUsedCount; i < MaxSenseTags; i++)
                if (senseTagRts[i].gameObject.activeSelf) senseTagRts[i].gameObject.SetActive(false);
        }

        void PlaceSenseTagUgui(Vector3 worldPos, string label, Color accent, float pulse)
        {
            float effRange = EffectiveSenseRadius;
            float dist = Vector3.Distance(transform.position, worldPos);
            if (dist > effRange) return;
            Vector3 sp = cachedSenseCam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.2f || sp.x < 20f || sp.x > Screen.width - 20f || sp.y < 20f || sp.y > Screen.height - 20f) return;

            float distFade = 1f - Mathf.Clamp01((dist - effRange * 0.75f) / (effRange * 0.25f));
            float a = visualAlpha * distFade * pulse;
            if (a <= 0.04f) return;

            int idx = senseUsedCount++;
            var rt = senseTagRts[idx];
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);

            Vector2 size = senseCanvasRt.sizeDelta;
            float nx = (sp.x / Mathf.Max(1f, Screen.width) - 0.5f) * size.x;
            float ny = (sp.y / Mathf.Max(1f, Screen.height) - 0.5f) * size.y;
            rt.anchoredPosition = new Vector2(nx, ny);
            senseTagGroups[idx].alpha = a;
            senseTagBars[idx].color = accent;
            senseTagTxts[idx].color = accent;
            if (senseTagTxts[idx].text != label) senseTagTxts[idx].text = label;
        }

        void OnEnable()
        {
            Instance = this;
        }

        void OnDisable()
        {
            if (sightVolume != null) sightVolume.weight = 0f;
            if (pupilLight != null) pupilLight.intensity = 0f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (sightProfile != null) Destroy(sightProfile);
        }

        void SetupUrpSightVolume()
        {
            var volGo = new GameObject("FieryEyes_URPSightVolume");
            volGo.transform.SetParent(transform, false);
            sightVolume = volGo.AddComponent<Volume>();
            sightVolume.isGlobal = true;
            sightVolume.priority = 115f;
            sightVolume.weight = 0f;

            sightProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var vig = sightProfile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.38f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.48f;
            vig.color.overrideState = true;
            vig.color.value = new Color(0.06f, 0.045f, 0.025f, 1f);

            var col = sightProfile.Add<ColorAdjustments>(true);
            col.contrast.overrideState = true;
            col.contrast.value = 18f;
            col.saturation.overrideState = true;
            col.saturation.value = -28f;
            col.colorFilter.overrideState = true;
            col.colorFilter.value = new Color(1.0f, 0.94f, 0.82f, 1f);
            sightVolume.profile = sightProfile;

            var lGo = new GameObject("FieryEyes_PupilGlow");
            lGo.transform.SetParent(transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.56f, 0.28f);
            pupilLight = lGo.AddComponent<Light>();
            pupilLight.type = LightType.Point;
            pupilLight.color = new Color(0.95f, 0.62f, 0.16f);
            pupilLight.range = 2.6f;
            pupilLight.intensity = 0f;
        }

        public bool IsUnlocked()
        {
            if (UnifiedSaveManager.HasAbility("fieryEyes")) return true;
            var cloud = CloudSomersaultController.Instance;
            return cloud != null && cloud.allowDevFreeFlight;
        }

        void Update()
        {
            bool active = IsActive;
            visualAlpha = Mathf.MoveTowards(visualAlpha, active ? 1f : 0f, Time.unscaledDeltaTime * (active ? 4.2f : 2.6f));

            if (sightVolume != null)
                sightVolume.weight = visualAlpha * 0.88f;
            if (pupilLight != null)
                pupilLight.intensity = visualAlpha * (1.15f + 0.25f * Mathf.Sin(Time.time * 7.5f));

            if (active)
            {
                if (SpellTalentCatalog.Has(SpellTalentId.EyePierce))
                {
                    if (playerMana != null) playerMana.Restore(3f * Time.deltaTime);
                    if (StaffFocusStanceSystem.Instance != null)
                        StaffFocusStanceSystem.Instance.AddFocus(8f * Time.deltaTime, silent: true);
                }
                if (Time.time >= nextScanAt)
                {
                    nextScanAt = Time.time + 1.0f;
                    RefreshSenseTargets();
                }
            }

            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
                return;

            if (Input.GetKeyDown(toggleKey))
                TryToggle();
        }

        public bool TryToggle()
        {
            if (IsActive)
            {
                activeUntil = 0f;
                FieryEyesToggled?.Invoke(false);
                return true;
            }

            if (!IsUnlocked())
            {
                Toast.Show("神通「火眼金睛」尚未解封（开发期可按 F8 或 F7 体验）", 2.0f);
                return false;
            }
            if (Time.time < readyAt)
            {
                Toast.Show($"火眼金睛调息中（{CooldownRemaining:0.0}s）", 1.2f);
                return false;
            }
            int flowRank = SpellTalentCatalog.Rank(SpellTalentId.EyeFlow);
            float actualMana = Mathf.Max(4f, manaCost - flowRank * 3f);
            float actualCd = Mathf.Max(4f, cooldown - flowRank * 2.0f);
            float actualDur = duration + SpellTalentCatalog.Rank(SpellTalentId.EyeSight) * 3.0f;

            if (playerMana != null && !playerMana.Has(actualMana))
            {
                Sfx.NoMana();
                Toast.Show("法力不足，无法开启火眼金睛", 1.5f);
                return false;
            }

            if (playerMana != null) playerMana.TrySpend(actualMana);
            activeUntil = Time.time + actualDur;
            readyAt = Time.time + actualCd;
            RefreshSenseTargets();

            Sfx.CombatCue("EyeCharge", 0.65f, 0.04f);
            FieryEyesToggled?.Invoke(true);
            Toast.Show("火眼金睛已开 · 辨妄真目洞悉隐藏石缝、古碑与妖魔破绽", 2.2f);
            return true;
        }

        void RefreshSenseTargets()
        {
            cachedCollectibles = FindObjectsOfType<CollectibleInteractable>();
            cachedMechanisms = FindObjectsOfType<MechanismInteractable>();
            cachedHittables = FindObjectsOfType<HittableWorldProp>();
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            float s = InkGoldUI.FitScale;
            if (IsUnlocked())
            {
                float cd = CooldownRemaining;
                bool ready = cd <= 0.05f;
                float hudA = HudImmersionCoordinator.GetCombatHudAlpha(playerHealth, playerMana, IsActive || !ready);
                if (hudA > 0.01f)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, hudA);
                    Rect r = HudImmersionCoordinator.GetAbilitySlotRect(1, 1, s);
                    InkGoldUI.DrawKunlunCard(r, (ready || IsActive) ? 0.86f : 0.65f, selected: IsActive, goldAccent: ready || IsActive);
                    string txt = IsActive ? $"[X] {(activeUntil - Time.time):0.0}s" : (ready ? "[X] 火眼" : $"[X] {cd:0.0}s");
                    InkGoldUI.DrawText(r, txt, InkGoldUI.SansFont, Mathf.RoundToInt(12f * s),
                        IsActive ? InkGoldUI.GoldBright : (ready ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted), TextAnchor.MiddleCenter);
                    GUI.color = prev;
                }
            }

            if (visualAlpha <= 0.02f) return;

            var cam = Camera.main;
            if (cam == null) return;

            GUI.depth = 9;
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.time * 4.5f);

            // 1. 透视收藏品 / 九门断史残页
            if (cachedCollectibles != null)
            {
                for (int i = 0; i < cachedCollectibles.Length; i++)
                {
                    var c = cachedCollectibles[i];
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    DrawGoldRuneSenseTag(cam, c.transform.position + Vector3.up * 0.9f, $"✦ {c.DisplayName}", InkGoldUI.GoldBright, s, pulse);
                }
            }

            // 2. 透视隐藏石缝 / 导雷桩 / 机关
            if (cachedMechanisms != null)
            {
                for (int i = 0; i < cachedMechanisms.Length; i++)
                {
                    var m = cachedMechanisms[i];
                    if (m == null || !m.gameObject.activeInHierarchy || m.IsActivated) continue;
                    DrawGoldRuneSenseTag(cam, m.transform.position + Vector3.up * 1.4f, $"◇ {m.DisplayName}", InkGoldUI.KunlunCyan, s, pulse);
                }
            }

            // 3. 透视《九门断史 · 卷三》建木树心虚空石缝伏笔点（Z3_A05_ThornHollow）
            if (WorldAnchorRegistry.TryGetPosition("Z3_A05_ThornHollow", out Vector3 hollowPos))
            {
                DrawGoldRuneSenseTag(cam, hollowPos + Vector3.up * 1.6f, "◈ 建木虚空石缝（古禁脉动）", InkGoldUI.GoldBright, s, pulse);
            }

            // 4. 透视可敲古钟 / 灵树
            if (cachedHittables != null)
            {
                for (int i = 0; i < cachedHittables.Length; i++)
                {
                    var h = cachedHittables[i];
                    if (h == null || !h.gameObject.activeInHierarchy) continue;
                    DrawGoldRuneSenseTag(cam, h.transform.position + Vector3.up * 1.4f, $"◈ {h.displayName}", InkGoldUI.GoldSoft, s, pulse);
                }
            }

            // 5. 透视 45m 内妖魔 / 秘境异兽弱点破绽
            var enemies = MythEnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                string weak = e.Def != null && !string.IsNullOrEmpty(e.Def.weakness) ? e.Def.weakness : "重击破防";
                if (weak.Length > 18) weak = weak.Substring(0, 18) + "…";
                string prefix = e.IsOptionalBoss ? "【秘境异兽】" : "【破绽】";
                DrawGoldRuneSenseTag(cam, e.transform.position + Vector3.up * (e.healthBarHeight + 0.65f),
                    $"{prefix}{weak}", InkGoldUI.Cinnabar, s, pulse);
            }
        }

        void DrawGoldRuneSenseTag(Camera cam, Vector3 worldPos, string label, Color accent, float s, float pulse)
        {
            float effRange = EffectiveSenseRadius;
            float dist = Vector3.Distance(transform.position, worldPos);
            if (dist > effRange) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z <= 0.2f) return;

            float distFade = 1f - Mathf.Clamp01((dist - effRange * 0.75f) / (effRange * 0.25f));
            float a = visualAlpha * distFade * pulse;
            if (a <= 0.04f) return;

            float w = Mathf.Clamp(label.Length * 11.5f * s + 28f * s, 118f * s, 272f * s);
            float h = 25f * s;
            Rect r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h * 0.5f, w, h);

            InkGoldUI.DrawInkBrushBack(r, new Color(0.02f, 0.026f, 0.030f, 0.80f * a));
            InkGoldUI.DrawFadeHairline(new Rect(r.x + 8f * s, r.yMax - 1f, r.width - 16f * s, 1f),
                new Color(accent.r, accent.g, accent.b, 0.65f * a));
            InkGoldUI.DrawText(r, $"{label} ({dist:0}m)", InkGoldUI.SansFont, Mathf.RoundToInt(11.5f * s),
                new Color(accent.r, accent.g, accent.b, a), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
