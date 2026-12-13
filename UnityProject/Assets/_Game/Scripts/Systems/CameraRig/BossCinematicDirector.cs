using System;
using UnityEngine;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.CameraRig
{
    public sealed class BossIntroVideoEntry
    {
        public string code;
        public string title;
        public string subtitle;
        public string fileName;
        public string monsterId;
        public string zoneId;
        public string durationLabel;
        public string synopsis;
    }

    /// <summary>
    /// 《忆西游》Boss 史诗演出、6 支 1080p 宋刻鎏金实拍登场过场与动作电影运镜总导演：
    /// 1. 首次遭遇六大 Boss / 里程碑（B01 巨灵神 / B02 毕方影 / B03 独足夔影 / B04 苍角土蝼首 / B05 黑金大圣指双阙 / B06 南天门仙阵）时，
    ///    自动 0.35s 黑渐隐播放 StreamingAssets/Cinematics/BossIntros/ 对应 1080p 2.20:1 实拍大片，播映期间冻结战斗 AI，
    ///    每档仅自动播一次并写入存档，播完丝滑切回 Boss 对峙瞬间并立即拉响战斗 OST；
    /// 2. 巨灵神 50% 血量转入二阶段：1.6 秒电影级慢动作（TimeScale 0.25）+ 低机位仰拍推近特写 +
    ///    震撼怒吼微震 + 动态雷云天光压暗 + 实时联动会话 A 的 _BattleDamage 战损着色器；
    /// 3. 悟空 [G] 处决、完美闪避识破与铜头铁臂弹反：专属动态 FOV 呼吸、45~75ms 命中顿帧与低仰角英雄镜头；
    /// 4. 所有相机位移/FOV 叠加均在下一帧可逆撤回，OnDisable/OnDestroy 强制归位 Time.timeScale 与天光强度，零漂移零泄漏。
    /// </summary>
    [DefaultExecutionOrder(930)]
    public sealed class BossCinematicDirector : MonoBehaviour
    {
        public const string BossIntroFlagPrefix = "BOSS_INTRO_PLAYED:";

        public static readonly BossIntroVideoEntry[] BossIntroCatalog =
        {
            new BossIntroVideoEntry
            {
                code = "B01",
                title = "巨灵神 · 雷雨踏云压双阙",
                subtitle = "第九重阊阖双阙守将 · 宣花大斧震天南",
                fileName = "BossIntros/YiXiYou_BossIntro_B01_Julingshen_1080p.mp4",
                monsterId = "MON_JULINGSHEN_BOSS",
                zoneId = "NH_Z9_ChangheGate",
                durationLabel = "00:07 · 1080p 2.20:1",
                synopsis = "乌云压顶，九霄惊雷撕裂双阙长阶。天庭镇门先锋巨灵神踏云坠地，单臂抡起丈八宣花大斧，威压直逼金箍大圣。"
            },
            new BossIntroVideoEntry
            {
                code = "B02",
                title = "毕方影 · 熔岩破烽火塔",
                subtitle = "第四重炎火烽台秘境 · 独足火灵焚空",
                fileName = "BossIntros/YiXiYou_BossIntro_B02_Bifang_1080p.mp4",
                monsterId = "MON_BIFANG_WARDEN",
                zoneId = "NH_Z4_EmberBeacon",
                durationLabel = "00:08 · 1080p 2.20:1",
                synopsis = "赤炎冲霄，残破古烽火塔在熔岩裂隙间震颤。山海火灵毕方影振翼破塔而出，青赤火羽如雨幕般席卷炙热崖台。"
            },
            new BossIntroVideoEntry
            {
                code = "B03",
                title = "独足夔影 · 紫金雷泽现真身",
                subtitle = "第六重雷泽古沼秘境 · 一吼震九霄",
                fileName = "BossIntros/YiXiYou_BossIntro_B03_KuiShadow_1080p.mp4",
                monsterId = "MON_KUI_THUNDER",
                zoneId = "NH_Z6_ThunderMarsh",
                durationLabel = "00:08 · 1080p 2.20:1",
                synopsis = "紫金电蛇游走于雷泽荒渊，巨兽独足踏地如雷鼓炸响。上古夔影自狂风暴雨中现出苍青真身，雷光贯满长空。"
            },
            new BossIntroVideoEntry
            {
                code = "B04",
                title = "苍角土蝼首 · 怒踏崖桥",
                subtitle = "第二重雨雾断桥秘境 · 铁角裂石",
                fileName = "BossIntros/YiXiYou_BossIntro_B04_Tulou_1080p.mp4",
                monsterId = "MON_TULOU_ALPHA",
                zoneId = "NH_Z2_CloudBridge",
                durationLabel = "00:08 · 1080p 2.20:1",
                synopsis = "山岚雨雾弥漫断桥石阶，四足重踏震落碎石。昆仑猛兽苍角土蝼首自浓雾低吼现身，双角寒芒直指来客。"
            },
            new BossIntroVideoEntry
            {
                code = "B05",
                title = "黑金大圣 · 孤影指双阙",
                subtitle = "第九重阊阖门 · 孤身问天",
                fileName = "BossIntros/YiXiYou_BossIntro_B05_Wukong_1080p.mp4",
                monsterId = "",
                zoneId = "NH_Z9_ChangheGate",
                durationLabel = "00:08 · 1080p 2.20:1",
                synopsis = "踏破八重险关，风卷赤红战披。黑金大圣执如意金箍棒孤立云阶尽头，抬棍遥指阊阖双阙，战意直冲三十三天。"
            },
            new BossIntroVideoEntry
            {
                code = "B06",
                title = "南天门 · 三十三天仙阵压顶",
                subtitle = "九重尽头 · 碧色琉璃三十三天",
                fileName = "BossIntros/YiXiYou_BossIntro_B06_SouthHeavenGate_1080p.mp4",
                monsterId = "",
                zoneId = "NH_Z9_ChangheGate",
                durationLabel = "00:08 · 1080p 2.20:1",
                synopsis = "云海翻涌开一线霞光，巍峨碧色琉璃南天门与三十三天仙阵凌空压顶，昭示上篇终幕之后更恢弘的天庭征途。"
            }
        };

        public static BossCinematicDirector Instance { get; private set; }
        public static event Action<string> BossIntroStarted;
        public static event Action<string> BossIntroFinished;

        public bool IsBossPhase2CinemaActive => phase2Remaining > 0.01f;
        public bool IsHeroActionCamActive => heroCamRemaining > 0.01f;
        public float ActiveBattleDamageLevel => currentBattleDamage;

        static readonly int PropBattleDamage = Shader.PropertyToID("_BattleDamage");

        Camera cachedCam;
        float appliedFovDelta;
        Vector3 appliedPosDelta;
        bool hasAppliedCamOverlay;

        // Boss 二阶段 1.6s 史诗演出状态
        const float Phase2CinemaDuration = 1.60f;
        float phase2Remaining;
        MythEnemyBase phase2Boss;
        Renderer[] phase2BossRenderers;
        MaterialPropertyBlock bossDamageMpb;
        float currentBattleDamage;
        bool ownsTimeScale;
        float savedAmbientIntensity = 1f;
        bool savedAmbientValid;

        // [G] 处决 / 完美闪避 / 弹反 英雄镜头状态
        float heroCamRemaining;
        float heroCamDuration = 0.55f;
        float heroTargetFovDelta;
        float heroLowAngleDrop;
        Vector3 heroFocusWorldPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            BossIntroStarted = null;
            BossIntroFinished = null;
        }

        public static BossCinematicDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<BossCinematicDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<BossCinematicDirector>();
            return Instance;
        }

        public static BossIntroVideoEntry GetBossIntroByCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            for (int i = 0; i < BossIntroCatalog.Length; i++)
            {
                if (string.Equals(BossIntroCatalog[i].code, code, StringComparison.OrdinalIgnoreCase))
                    return BossIntroCatalog[i];
            }
            return null;
        }

        public static BossIntroVideoEntry GetBossIntroByMonsterId(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            string upper = monsterId.ToUpperInvariant();
            for (int i = 0; i < BossIntroCatalog.Length; i++)
            {
                string mid = BossIntroCatalog[i].monsterId;
                if (string.IsNullOrEmpty(mid)) continue;
                if (string.Equals(mid, upper, StringComparison.OrdinalIgnoreCase))
                    return BossIntroCatalog[i];
            }
            if (upper.Contains("JULINGSHEN")) return BossIntroCatalog[0];
            if (upper.Contains("BIFANG")) return BossIntroCatalog[1];
            if (upper.Contains("KUI")) return BossIntroCatalog[2];
            if (upper.Contains("TULOU_ALPHA")) return BossIntroCatalog[3];
            return null;
        }

        public static bool HasPlayedBossIntro(string code)
        {
            return !string.IsNullOrEmpty(code) && UnifiedSaveManager.HasWorldFlag(BossIntroFlagPrefix + code);
        }

        /// <summary>
        /// 播放 6 支 1080p 宋刻鎏金 Boss 实拍过场之一（支持首次遭遇自动播与影集重温）：
        /// - 非 forceReplay 时严格按存档每档仅播一次；
        /// - 播映期间由 StoryVideoPlayer 自动冻结战斗 AI、静音压低背景乐，播完立刻拉响 Boss 战曲与对峙微震。
        /// </summary>
        public static bool TryPlayBossIntro(string code, string engagedMonsterId = null, Action onDone = null, bool forceReplay = false)
        {
            var entry = GetBossIntroByCode(code);
            if (entry == null) return false;
            if (!forceReplay && HasPlayedBossIntro(entry.code)) return false;
            if (!StoryVideoPlayer.HasStreamingVideo(entry.fileName)) return false;
            if (!forceReplay && (StoryVideoPlayer.IsPlaying || NineHeavenCutscenePlayer.IsPlaying)) return false;

            if (!forceReplay)
            {
                UnifiedSaveManager.SetWorldFlag(BossIntroFlagPrefix + entry.code, "1");
                if (entry.code == "B01")
                {
                    // 标记旧 L2 巨灵神入场已播，避免 1080p 大片结束后重复播放旧实机镜头
                    UnifiedSaveManager.SetWorldFlag("CS_PLAYED:CS_NH_07_JULINGSHEN_INTRO", "1");
                    UnifiedSaveManager.SetWorldFlag("CS_PLAYED:CS_NH_04_JULINGSHEN_INTRO", "1");
                }
                UnifiedSaveManager.AutoSave();
            }

            string targetMonster = !string.IsNullOrEmpty(engagedMonsterId) ? engagedMonsterId : entry.monsterId;
            BossIntroStarted?.Invoke(entry.code);

            return StoryVideoPlayer.Play(entry.fileName, entry.title, () =>
            {
                if (!forceReplay)
                {
                    // 播完丝滑切回 Boss 对峙瞬间：立即拉响战斗 OST、亮起 Boss 水墨名牌并补一记开战微震
                    NineHeavenAudioDirector.EnsureExists().TriggerPostBossIntroCombatResume(targetMonster);
                    if (!string.IsNullOrEmpty(targetMonster))
                    {
                        var hud = FindObjectOfType<CombatHUD>();
                        if (hud != null)
                            hud.ShowBossNameplate(entry.title, entry.subtitle, phaseCrack: false);
                        CombatFeelJuice.TriggerDataDriven(0f, 0.24f, Vector3.back);
                    }
                    UnifiedSaveManager.AutoSave();
                }
                BossIntroFinished?.Invoke(entry.code);
                onDone?.Invoke();
            }, forceLetterbox: false, skipDelaySec: 0.65f);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            bossDamageMpb = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            Instance = this;
            MythEnemyBase.OnBossPhaseChanged += HandleBossPhaseChanged;
            MythEnemyBase.OnExecutionFinisherPerformed += HandleExecutionFinisher;
            StaffFocusStanceSystem.PerfectDodgeTriggered += HandlePerfectDodge;
            IronBodyAbility.PerfectParryTriggered += HandlePerfectParry;
            CombatEventBus.OnEnemyEngaged += HandleEnemyEngagedForIntro;
        }

        void OnDisable()
        {
            MythEnemyBase.OnBossPhaseChanged -= HandleBossPhaseChanged;
            MythEnemyBase.OnExecutionFinisherPerformed -= HandleExecutionFinisher;
            StaffFocusStanceSystem.PerfectDodgeTriggered -= HandlePerfectDodge;
            IronBodyAbility.PerfectParryTriggered -= HandlePerfectParry;
            CombatEventBus.OnEnemyEngaged -= HandleEnemyEngagedForIntro;
            RestoreAllSafely();
        }

        void OnDestroy()
        {
            RestoreAllSafely();
            if (Instance == this) Instance = null;
        }

        void HandleEnemyEngagedForIntro(string monsterId, Vector3 pos, bool isBoss)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            if (IsExternallyPaused() || StoryVideoPlayer.IsPlaying || NineHeavenCutscenePlayer.IsPlaying) return;
            // 土地庙演武试炼期间不打断练习，仅在真实世界首次遭遇时自动播映
            if (ShrineSparTrialController.Instance != null && ShrineSparTrialController.Instance.IsTrialActive) return;

            var entry = GetBossIntroByMonsterId(monsterId);
            if (entry == null || HasPlayedBossIntro(entry.code)) return;
            TryPlayBossIntro(entry.code, monsterId, onDone: null, forceReplay: false);
        }

        void HandleBossPhaseChanged(MythEnemyBase boss, int newPhase)
        {
            if (boss == null || newPhase < 2) return;
            TriggerBossPhase2Cinema(boss);
        }

        public void TriggerBossPhase2Cinema(MythEnemyBase boss)
        {
            if (boss == null) return;
            phase2Boss = boss;
            phase2Remaining = Phase2CinemaDuration;
            phase2BossRenderers = boss.GetComponentsInChildren<Renderer>(true);
            currentBattleDamage = 0f;

            if (!savedAmbientValid)
            {
                savedAmbientIntensity = RenderSettings.ambientIntensity;
                savedAmbientValid = true;
            }

            if (!IsExternallyPaused())
            {
                ownsTimeScale = true;
                Time.timeScale = 0.25f;
            }

            // 联动战鼓怒吼微震与后处理雷云冲激
            CombatFeelJuice.TriggerDataDriven(0.065f, 0.58f, Vector3.down);
            CombatFeelJuice.TriggerStaggerBreak(boss.transform.position + Vector3.up * 2.2f, isBoss: true);

            var hud = FindObjectOfType<CombatHUD>();
            if (hud != null)
            {
                bool isUwBoss = boss.monsterId == "MON_UW_GATE_WARDEN" || boss.monsterId == "MON_UNDERWORLD_BOSS";
                hud.ShowBossNameplate(boss.DisplayName, isUwBoss ? "二阶段 · 鬼门渊锁百鬼恸" : "二阶段 · 开山镇岳", phaseCrack: true);
            }
        }

        void HandleExecutionFinisher(MythEnemyBase victim)
        {
            if (victim == null) return;
            heroFocusWorldPos = victim.transform.position + Vector3.up * 1.4f;
            heroCamDuration = 0.68f;
            heroCamRemaining = heroCamDuration;
            heroTargetFovDelta = -6.5f;
            heroLowAngleDrop = -0.48f;
            CombatFeelJuice.TriggerDataDriven(0.072f, 0.42f, Vector3.down);
        }

        void HandlePerfectDodge(Vector3 pos)
        {
            heroFocusWorldPos = pos + Vector3.up * 1.2f;
            heroCamDuration = 0.42f;
            heroCamRemaining = heroCamDuration;
            heroTargetFovDelta = 4.2f;
            heroLowAngleDrop = -0.22f;
            CombatFeelJuice.TriggerDataDriven(0.048f, 0.16f, Vector3.back);
        }

        void HandlePerfectParry(Vector3 pos)
        {
            heroFocusWorldPos = pos + Vector3.up * 1.3f;
            heroCamDuration = 0.52f;
            heroCamRemaining = heroCamDuration;
            heroTargetFovDelta = -5.0f;
            heroLowAngleDrop = -0.34f;
            CombatFeelJuice.TriggerDataDriven(0.062f, 0.34f, Vector3.forward);
        }

        static bool IsExternallyPaused()
        {
            return MainMenu.IsOpen || GameFlow.IsPausedModal || InkGoldUI.ShouldPauseWorld || PhotoModeController.IsOpen || StoryVideoPlayer.IsPlaying;
        }

        void Update()
        {
            UndoCameraOverlay();

            if (IsExternallyPaused())
            {
                if (ownsTimeScale) ownsTimeScale = false;
                return;
            }

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (phase2Remaining > 0f)
            {
                phase2Remaining = Mathf.Max(0f, phase2Remaining - udt);
                float p = 1f - (phase2Remaining / Phase2CinemaDuration);

                // 1. 电影级 0.35s 开场顿帧（0.04x）→ 0.25x 怒吼慢放 → 平滑归位 1.0
                if (ownsTimeScale)
                {
                    if (phase2Remaining <= 0.001f)
                    {
                        ownsTimeScale = false;
                        Time.timeScale = 1f;
                    }
                    else
                    {
                        float elapsedCinema = Phase2CinemaDuration - phase2Remaining;
                        if (elapsedCinema < 0.35f)
                            Time.timeScale = 0.04f;
                        else if (p < 0.68f)
                            Time.timeScale = 0.25f;
                        else
                            Time.timeScale = Mathf.Lerp(0.25f, 1f, (p - 0.68f) / 0.32f);
                    }
                }

                // 2. 动态雷云天光压暗（低谷压至 58% 随后恢复至 86% 战局氛围）
                if (savedAmbientValid)
                {
                    float darkK = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                    RenderSettings.ambientIntensity = Mathf.Lerp(savedAmbientIntensity, savedAmbientIntensity * 0.56f, darkK);
                    if (phase2Remaining <= 0.001f)
                    {
                        RenderSettings.ambientIntensity = savedAmbientIntensity;
                        savedAmbientValid = false;
                    }
                }

                // 3. 平滑驱动会话 A 的 _BattleDamage 战损着色器属性（零材质克隆泄漏）
                currentBattleDamage = Mathf.Clamp01(Mathf.Lerp(0f, 0.88f, p * 1.15f));
                ApplyBattleDamageToBoss(currentBattleDamage);
            }

            if (heroCamRemaining > 0f)
                heroCamRemaining = Mathf.Max(0f, heroCamRemaining - udt);
        }

        void LateUpdate()
        {
            if (IsExternallyPaused()) return;
            if (phase2Remaining <= 0.001f && heroCamRemaining <= 0.001f) return;

            if (cachedCam == null) cachedCam = Camera.main;
            if (cachedCam == null) return;

            float fovDelta = 0f;
            Vector3 posDelta = Vector3.zero;

            if (phase2Remaining > 0.001f && phase2Boss != null)
            {
                float p = 1f - (phase2Remaining / Phase2CinemaDuration);
                float env = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                Vector3 toBoss = phase2Boss.transform.position + Vector3.up * 2.2f - cachedCam.transform.position;
                Vector3 pushDir = toBoss.sqrMagnitude > 0.1f ? toBoss.normalized : cachedCam.transform.forward;

                // 低机位推近仰拍 + 怒吼微震
                float roarJitter = Mathf.Sin(Time.unscaledTime * 52f) * 0.06f * env;
                posDelta += pushDir * (1.55f * env) + new Vector3(roarJitter, -0.62f * env, 0f);
                fovDelta += -7.5f * env;
            }
            else if (heroCamRemaining > 0.001f)
            {
                float p = 1f - (heroCamRemaining / Mathf.Max(0.1f, heroCamDuration));
                float env = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                Vector3 toTarget = heroFocusWorldPos - cachedCam.transform.position;
                Vector3 pushDir = toTarget.sqrMagnitude > 0.1f ? toTarget.normalized : cachedCam.transform.forward;

                posDelta += pushDir * (0.65f * env) + Vector3.up * (heroLowAngleDrop * env);
                fovDelta += heroTargetFovDelta * env;
            }

            cachedCam.transform.position += posDelta;
            cachedCam.fieldOfView = Mathf.Clamp(cachedCam.fieldOfView + fovDelta, 28f, 74f);
            appliedPosDelta = posDelta;
            appliedFovDelta = fovDelta;
            hasAppliedCamOverlay = true;
        }

        void UndoCameraOverlay()
        {
            if (!hasAppliedCamOverlay) return;
            hasAppliedCamOverlay = false;
            if (cachedCam != null)
            {
                cachedCam.transform.position -= appliedPosDelta;
                cachedCam.fieldOfView = Mathf.Clamp(cachedCam.fieldOfView - appliedFovDelta, 28f, 74f);
            }
            appliedPosDelta = Vector3.zero;
            appliedFovDelta = 0f;
        }

        void ApplyBattleDamageToBoss(float value)
        {
            if (phase2BossRenderers == null || bossDamageMpb == null) return;
            for (int i = 0; i < phase2BossRenderers.Length; i++)
            {
                var r = phase2BossRenderers[i];
                if (r == null) continue;
                var sm = r.sharedMaterial;
                if (sm == null || !sm.HasProperty(PropBattleDamage)) continue;
                r.GetPropertyBlock(bossDamageMpb);
                bossDamageMpb.SetFloat(PropBattleDamage, value);
                r.SetPropertyBlock(bossDamageMpb);
            }
        }

        void RestoreAllSafely()
        {
            UndoCameraOverlay();
            phase2Remaining = 0f;
            heroCamRemaining = 0f;
            if (ownsTimeScale)
            {
                ownsTimeScale = false;
                if (!IsExternallyPaused()) Time.timeScale = 1f;
            }
            if (savedAmbientValid)
            {
                RenderSettings.ambientIntensity = savedAmbientIntensity;
                savedAmbientValid = false;
            }
        }
    }
}
