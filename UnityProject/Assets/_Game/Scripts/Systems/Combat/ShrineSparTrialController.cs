using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.VFX3A;
using Zaomeng.Systems.Visuals;

namespace Zaomeng.Systems.Combat
{
    public sealed class SparTrialDef
    {
        public string id;
        public string name;
        public string subtitle;
        public string practiceTip;
        public int rewardEssence;
        public Color accentColor;
    }

    /// <summary>
    /// 《忆西游》星官云台「演武试炼」单挑演武场控制器（0-GC Update · 100% 实模 3A 对手）：
    /// - 随时唤出镇阶天将 / 毕方火羽 / 双妖围猎 / 巨灵神影四档真实 3A 对手（通过 NineHeavenV4VisualBridge 零重复自动装配高模与活态动画）；
    /// - 开战前自动补满玩家气血、法力、葫芦口数并注入 1 段如意斗意，方便立刻演练切手识破、棍花挡箭、毫毛分身与葫芦泡酒；
    /// - 全部击败后自动结算演武大胜奖励与葫芦斟满；支持随时「收兵清场」。
    /// </summary>
    public sealed class ShrineSparTrialController : MonoBehaviour
    {
        public static ShrineSparTrialController Instance { get; private set; }

        public static readonly SparTrialDef[] Trials =
        {
            new SparTrialDef
            {
                id = "spar_guard_seethrough",
                name = "镇阶天将 · 识破初试",
                subtitle = "切手识破专练 · 1 尊",
                practiceTip = "轻击连段中见前摇点按右键触发【识破·破棍式】，1 秒内再点右键派生【斩棍式】！",
                rewardEssence = 80,
                accentColor = new Color(0.92f, 0.78f, 0.42f, 1f)
            },
            new SparTrialDef
            {
                id = "spar_bifang_spin",
                name = "毕方火羽 · 棍花挡箭",
                subtitle = "旋棍反弹专练 · 1 尊",
                practiceTip = "毕方扇火齐射时，长按 LeftCtrl / RightCtrl / LT+RB 旋【棍花】金光反弹火羽！",
                rewardEssence = 120,
                accentColor = new Color(0.98f, 0.48f, 0.22f, 1f)
            },
            new SparTrialDef
            {
                id = "spar_dual_clones",
                name = "双妖围猎 · 毫毛群殴",
                subtitle = "土蝼 + 钦原 · 2 尊",
                practiceTip = "按 [F] 吹出 2–3 尊真·毫毛分身 120° 包抄围殴，按 [1 / U] 饮泡酒葫芦霸体硬拼！",
                rewardEssence = 160,
                accentColor = new Color(0.56f, 0.84f, 0.78f, 1f)
            },
            new SparTrialDef
            {
                id = "spar_julingshen_duel",
                name = "巨灵神影 · 终极死斗",
                subtitle = "两阶段 Boss 演武 · 1 尊",
                practiceTip = "九重天守关大将全招式演武：慢刀识破、弹道棍花、破势处决与擎天如意击一站全测！",
                rewardEssence = 260,
                accentColor = new Color(0.96f, 0.28f, 0.22f, 1f)
            },
            new SparTrialDef
            {
                id = "spar_underworld_warden",
                name = "鬼门锁魂判官 · 幽冥镇关",
                subtitle = "第一幕 Boss 演武 · 1 尊",
                practiceTip = "单挑幽冥镇关使：铁戟锁链两阶段压迫，善用切手识破与铜头铁臂崩解判官架势！",
                rewardEssence = 220,
                accentColor = new Color(0.36f, 0.86f, 0.72f, 1f)
            }
        };

        readonly List<MythEnemyBase> activeSparEnemies = new List<MythEnemyBase>(4);
        SparTrialDef activeTrial;
        bool trialActive;

        public bool IsTrialActive => trialActive;
        public string ActiveTrialName => activeTrial != null ? activeTrial.name : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static ShrineSparTrialController EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<ShrineSparTrialController>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<ShrineSparTrialController>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            DismissCurrentTrial(silent: true);
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!trialActive) return;

            bool anyAlive = false;
            for (int i = activeSparEnemies.Count - 1; i >= 0; i--)
            {
                var e = activeSparEnemies[i];
                if (e == null)
                {
                    activeSparEnemies.RemoveAt(i);
                    continue;
                }
                if (!e.IsDead && e.Health != null && e.Health.IsAlive)
                    anyAlive = true;
            }

            if (!anyAlive)
            {
                CompleteCurrentTrialVictory();
            }
        }

        public bool StartTrial(int trialIndex, GameObject playerGo = null)
        {
            if (trialIndex < 0 || trialIndex >= Trials.Length) return false;
            var def = Trials[trialIndex];

            if (playerGo == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) playerGo = tc.gameObject;
            }
            if (playerGo == null)
            {
                Toast.Show("未找到主角，无法开启演武试炼", 1.8f);
                return false;
            }

            DismissCurrentTrial(silent: true);

            // 战前整备：补满气血、法力、葫芦口数并注入 1 段如意斗意
            var hp = playerGo.GetComponent<Damageable>();
            if (hp != null) hp.ResetHealth();
            var mp = playerGo.GetComponent<ManaPool>();
            if (mp != null) mp.Restore(mp.maxMana);
            var rs = playerGo.GetComponent<RealmStatus>();
            if (rs != null) rs.Clear();
            GourdBrewSystem.Instance?.RefillCharges(silent: true);
            var stance = StaffFocusStanceSystem.Instance;
            if (stance != null && stance.FocusValue < 100f)
                stance.AddFocus(100f - stance.FocusValue, silent: true);

            Vector3 fwd = playerGo.transform.forward;
            var tcComp = playerGo.GetComponent<TravelController>();
            if (tcComp != null && tcComp.visualPivot != null)
                fwd = Quaternion.Euler(0f, -tcComp.modelYawOffset, 0f) * tcComp.visualPivot.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 origin = playerGo.transform.position;

            switch (trialIndex)
            {
                case 0:
                    SpawnSparUnit<GuardianMeleeAI>("MON_CELESTIAL_GUARD", origin + fwd * 7.2f, origin.y, fwd, 2.2f, flying: false);
                    break;
                case 1:
                    SpawnSparUnit<BifangEmberAI>("MON_BIFANG_WARDEN", origin + fwd * 9.5f, origin.y, fwd, 2.8f, flying: false);
                    break;
                case 2:
                    SpawnSparUnit<TulouChargerAI>("MON_TULOU_ALPHA", origin + fwd * 8.2f - right * 2.6f, origin.y, fwd, 2.35f, flying: false);
                    SpawnSparUnit<QinyuanFlyingAI>("MON_QINYUAN_MATRIARCH", origin + fwd * 8.6f + right * 2.6f, origin.y + 2.4f, fwd, 1.55f, flying: true);
                    break;
                case 3:
                    SpawnSparUnit<JulingshenBossAI>("MON_JULINGSHEN_BOSS", origin + fwd * 10.5f, origin.y, fwd, 4.2f, flying: false);
                    break;
                default:
                    SpawnSparUnit<Zaomeng.Realms.UnderworldGateBossAI>("MON_UW_GATE_WARDEN", origin + fwd * 9.8f, origin.y, fwd, 3.2f, flying: false);
                    break;
            }

            // 立刻触发 NineHeavenV4VisualBridge 同帧装配真实 3A 高模与活态动画系统
            var bridge = FindObjectOfType<NineHeavenV4VisualBridge>();
            if (bridge != null) bridge.ScanAndUpgradeAll();

            activeTrial = def;
            trialActive = activeSparEnemies.Count > 0;
            Sfx.UiBossAlertGong(trialIndex >= 3);
            Toast.Show($"演武启阵【{def.name}】· {def.practiceTip}", 3.6f);
            return trialActive;
        }

        void SpawnSparUnit<T>(string monsterId, Vector3 rawPos, float fallbackY, Vector3 playerFwd, float colliderHeight, bool flying) where T : MythEnemyBase
        {
            Vector3 pos = flying
                ? new Vector3(rawPos.x, fallbackY, rawPos.z)
                : WukongHairCloneSystem.SnapToGround(rawPos, fallbackY);

            var go = new GameObject("[SparTrial]_" + monsterId);
            go.SetActive(false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(-playerFwd, Vector3.up);

            var ai = go.AddComponent<T>();
            ai.monsterId = monsterId;

            if (go.GetComponent<Collider>() == null)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.height = colliderHeight;
                cap.radius = Mathf.Clamp(colliderHeight * 0.25f, 0.48f, 1.15f);
                cap.center = new Vector3(0f, colliderHeight * 0.5f, 0f);
            }

            go.SetActive(true);
            activeSparEnemies.Add(ai);
            Vfx.HeavySmash(pos, Vector3.up, 1.65f);
        }

        public void DismissCurrentTrial(bool silent = false)
        {
            for (int i = activeSparEnemies.Count - 1; i >= 0; i--)
            {
                var e = activeSparEnemies[i];
                if (e != null)
                {
                    if (!silent)
                        WukongHairCloneSystem.SpawnGoldenHairPoof(e.transform.position + Vector3.up * 1.2f, 16);
                    Destroy(e.gameObject);
                }
            }
            activeSparEnemies.Clear();
            bool hadActive = trialActive;
            trialActive = false;
            activeTrial = null;
            if (!silent && hadActive)
            {
                Sfx.UiClick();
                Toast.Show("演武场已收兵清场", 1.5f);
            }
        }

        void CompleteCurrentTrialVictory()
        {
            var finished = activeTrial;
            trialActive = false;
            activeTrial = null;
            activeSparEnemies.Clear();

            int reward = finished != null ? finished.rewardEssence : 100;
            Progress.RefundEssenceDirect(reward);
            GourdBrewSystem.Instance?.RefillCharges(silent: true);
            Sfx.UiLevelUp();

            string title = finished != null ? finished.name : "星官演武";
            AchievementTracker.UnlockCombatMastery(AchievementTracker.AchShrineSparVictory, "星官演武", $"演武试炼击败【{title}】夺胜", 80);
            Toast.Show($"演武大胜！【{title}】通关 · 获赠 {reward} 灵蕴并斟满仙酿葫芦！", 3.2f);
        }
    }
}
