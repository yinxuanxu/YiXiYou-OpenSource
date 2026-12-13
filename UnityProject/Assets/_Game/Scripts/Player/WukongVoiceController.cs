using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;

namespace Zaomeng
{
    /// <summary>
    /// 猴哥（《黑神话：悟空》式克制纯发力拟声风格）旁路战斗气声控制器：
    /// - 完整接通 Resources/Voice/Wukong/Combat/ 全部实录音库（轻中重发力 / dodge / charge / parry_counter / ruyi_slam / execution / cloud_summon / skill / low_hp_breath）
    ///   并优先热加载会话 D 新增的 6 条 V16 大圣招式喝声（v16_seethrough / v16_pillar_slam / v16_thrust_lance / v16_staff_spin / v16_hair_clone / v16_gourd_exhale，未入库自动无缝回退）；
    /// - 绝不喊中二台词，全部使用真武打发力气声与嘶吼拟声，预留 VoiceDirector.WukongLipEnvelope 嘴型信号口。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WukongVoiceController : MonoBehaviour
    {
        TravelCombat combat;
        TravelController travel;
        Damageable health;

        bool wasAttacking;
        bool wasDodging;
        bool wasCharging;
        int lastAction = -1;
        bool finisherEffortPlayed;
        bool ultimateEffortPlayed;
        float lastActionStartAt = -10f;
        float nextLowHpBreathAt;

        /// <summary>
        /// 优先播放会话 D V16 大圣专属招式喝声（Voice/Wukong/Combat/<v16Cue>），未入库时无损回退至现有实录战斗气声库。
        /// </summary>
        public static void PlayCombat3AShout(string v16CueKey, string fallbackCueKey, int unusedVariantHint = 0, float volumeScale = 0.96f)
        {
            if (!Application.isPlaying) return;
            var vd = VoiceDirector.EnsureExists();
            if (vd == null) return;
            if (!string.IsNullOrEmpty(v16CueKey) && vd.PlayWukongCombatCue(v16CueKey, chance: 1f, cooldownSec: 1.4f, volumeScale: volumeScale))
                return;
            if (!string.IsNullOrEmpty(fallbackCueKey))
                vd.PlayWukongCombatCue(fallbackCueKey, chance: 0.92f, cooldownSec: 1.6f, volumeScale: volumeScale);
        }

        void Awake()
        {
            combat = GetComponent<TravelCombat>();
            travel = GetComponent<TravelController>();
            health = GetComponent<Damageable>();
        }

        void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += HandleDamaged;
                health.Died += HandleDied;
            }
            if (travel != null) travel.PerfectDodged += HandlePerfectDodged;
            CloudSomersaultController.StateChanged += HandleCloudStateChanged;
            MythEnemyBase.OnExecutionFinisherPerformed += HandleExecutionFinisher;
        }

        void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
                health.Died -= HandleDied;
            }
            if (travel != null) travel.PerfectDodged -= HandlePerfectDodged;
            CloudSomersaultController.StateChanged -= HandleCloudStateChanged;
            MythEnemyBase.OnExecutionFinisherPerformed -= HandleExecutionFinisher;
        }

        void Update()
        {
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (combat == null) return;

            bool attacking = combat.IsAttacking;
            int act = attacking ? combat.CurrentAction : 0;
            float phase = attacking ? combat.ActionPhase01 : 0f;

            // 闪避短促吐气
            bool dodgingNow = travel != null && travel.IsDodging;
            if (dodgingNow && !wasDodging)
                VoiceDirector.EnsureExists().PlayWukongCombatCue("dodge", chance: 0.42f, cooldownSec: 2.2f, volumeScale: 0.78f);
            wasDodging = dodgingNow;

            // 三棍势蓄力吐气
            var stance = StaffFocusStanceSystem.Instance;
            bool chargingNow = stance != null && stance.IsCharging;
            if (chargingNow && !wasCharging)
                VoiceDirector.EnsureExists().PlayWukongCombatCue("charge", chance: 0.65f, cooldownSec: 3.0f, volumeScale: 0.84f);
            wasCharging = chargingNow;

            // 低血量喘息（克制 14s 冷却）
            if (health != null && health.IsAlive && health.HealthPercent <= 0.26f && Time.time >= nextLowHpBreathAt)
            {
                nextLowHpBreathAt = Time.time + 14f;
                VoiceDirector.EnsureExists().PlayWukongCombatCue("low_hp_breath", chance: 0.85f, cooldownSec: 12f, volumeScale: 0.72f);
            }

            bool newActionStarted = attacking && (!wasAttacking || act != lastAction || (Time.time - lastActionStartAt > 0.35f && phase < 0.08f));
            if (newActionStarted)
            {
                lastActionStartAt = Time.time;
                finisherEffortPlayed = false;
                ultimateEffortPlayed = false;
                TriggerActionEffort(act);
            }

            if (attacking)
            {
                if (act == TravelCombat.FinisherAction && !finisherEffortPlayed && phase >= 0.22f)
                {
                    finisherEffortPlayed = true;
                    if (!VoiceDirector.EnsureExists().PlayWukongCombatCue("ruyi_slam", chance: 0.88f, cooldownSec: 2.0f, volumeScale: 1.0f))
                        VoiceDirector.EnsureExists().PlayWukongCombatCue("effort_heavy", chance: 0.88f, cooldownSec: 2.0f, volumeScale: 1.0f);
                }
                else if (act == 8 && !ultimateEffortPlayed && phase >= 0.45f)
                {
                    ultimateEffortPlayed = true;
                    VoiceDirector.EnsureExists().PlayWukongCombatCue("effort_heavy", chance: 0.95f, cooldownSec: 3.0f, volumeScale: 1.02f);
                }
            }

            wasAttacking = attacking;
            lastAction = act;
        }

        void TriggerActionEffort(int act)
        {
            var vd = VoiceDirector.EnsureExists();
            if (act == TravelCombat.FinisherAction || act == 8)
                return;

            if (act == 6 || act == 7)
            {
                if (!vd.PlayWukongCombatCue("skill", chance: 0.68f, cooldownSec: 2.6f, volumeScale: 0.92f))
                    vd.PlayWukongCombatCue("effort_mid", chance: 0.65f, cooldownSec: 2.4f, volumeScale: 0.92f);
            }
            else if (act == 4 || act == 5)
            {
                vd.PlayWukongCombatCue("effort_light", chance: 0.35f, cooldownSec: 2.5f, volumeScale: 0.82f);
            }
            else if (act == 3 || act == TravelCombat.ThrustAction)
            {
                vd.PlayWukongCombatCue("effort_mid", chance: 0.45f, cooldownSec: 1.8f, volumeScale: 0.86f);
            }
            else if (act == 1 || act == 2)
            {
                vd.PlayWukongCombatCue("effort_light", chance: 0.26f, cooldownSec: 2.0f, volumeScale: 0.78f);
            }
        }

        void HandlePerfectDodged(DamageInfo _)
        {
            PlayCombat3AShout("v16_seethrough", "parry_counter", 3, 0.90f);
        }

        void HandleExecutionFinisher(MythEnemyBase _)
        {
            VoiceDirector.EnsureExists().PlayWukongCombatCue("execution", chance: 1.0f, cooldownSec: 2.0f, volumeScale: 1.0f);
        }

        void HandleDamaged(DamageInfo info)
        {
            if (info.amount < 2f) return;
            VoiceDirector.EnsureExists().PlayWukongCombatCue("hurt", chance: 0.75f, cooldownSec: 1.6f, volumeScale: 0.92f);
        }

        void HandleDied(DamageInfo info)
        {
            VoiceDirector.EnsureExists().PlayWukongCombatCue("hurt", chance: 1.0f, cooldownSec: 0f, volumeScale: 1.0f);
        }

        void HandleCloudStateChanged(CloudFlightState next)
        {
            if (next == CloudFlightState.SummonCloud)
            {
                if (!VoiceDirector.EnsureExists().PlayWukongCombatCue("cloud_summon", chance: 0.72f, cooldownSec: 6.0f, volumeScale: 0.84f))
                    VoiceDirector.EnsureExists().PlayWukongCombatCue("effort_light", chance: 0.28f, cooldownSec: 8.0f, volumeScale: 0.76f);
            }
        }
    }
}
