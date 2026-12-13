using UnityEngine;

namespace Zaomeng
{
    /// <summary>环境/妖鸟状态类型。B1 的 RealmStatus 与 A4 的 HazardVolume / TravelEnemyAI 共用。</summary>
    public enum StatusType
    {
        Freeze,     // 冰晶雪峰：寒霜减速 + 叠层冰封定身
        Burn,       // 炽焰火山/金乌：灼烧 + 持续掉血
        Shock,      // 雷暴紫电：短暂麻痹定身 + 雷击感电
        Entangle,   // 巨树森林：棘藤/毒雾减速 + 持续掉血
        Fall,       // 石林天阶：断崖落石/重啄震荡 -> 震伤减速 + 短暂硬直
        Sunder,     // 天宫破甲：护甲破碎 -> 受击伤害 +20%
        ManaDrain   // 云台灵压：蚀灵干扰 -> 灵压微减速
    }

    /// <summary>
    /// 九重天沿途机关：统一「地形解释机关 + 周期预警 + 爆发掉血与短暂定身 + 脱困保护期」。
    /// 全部五类机关均采用 休眠(安全通行) -> 预警(发光/电弧提示) -> 爆发(单次触发) 三拍循环，
    /// 每次触发后强制给予玩家充足的脱困免疫窗口，绝不会连续定死玩家。
    /// </summary>
    public class HazardVolume : MonoBehaviour
    {
        public enum Phase { Dormant, Warning, Active }

        [Header("区域")]
        public float radius = 3f;
        public int tier = 0;
        public string displayName = "";

        [Header("效果（掉血 + 短暂定身 + 脱困免疫）")]
        public StatusType effectType = StatusType.Freeze;
        [Tooltip("触发瞬间直接扣除的生命值")]
        public float instantDamage = 12f;
        [Tooltip("持续每秒伤害（通过 RealmStatus 结算）")]
        public float damagePerSecond = 4f;
        [Tooltip("定身/硬直秒数（受 TravelController 上限与免疫窗口保护）")]
        public float immobilizeDuration = 1.0f;
        [Tooltip("定身解除后的脱困免疫秒数，确保玩家能跑出机关区")]
        public float postImmobilizeImmunity = 3.5f;
        [Tooltip("状态持续秒数")]
        public float duration = 2.8f;
        [Tooltip("状态期间移速倍率")]
        [Range(0.45f, 1f)] public float moveMultiplier = 0.72f;
        public int stacks = 1;

        [Header("周期节奏（安全通行 -> 预警 -> 单次爆发）")]
        public bool useCycle = true;
        public float dormantTime = 2.4f;
        public float warningTime = 1.05f;
        public float activeTime = 0.90f;
        public float hitCooldown = 3.8f;

        [Header("视觉联动")]
        public Color warningEmission = new Color(1f, 0.55f, 0.12f);
        public Color activeEmission = new Color(1f, 0.25f, 0.05f);
        public Transform[] conductPillars;

        [Tooltip("关闭后该机关不施加任何效果，便于单独排错")]
        public bool active = true;

        float cycleClock;
        int currentCycleIndex;
        int lastHitCycleIndex = -1;
        float nextHitAllowedTime;
        Phase currentPhase = Phase.Dormant;
        Renderer[] cachedRenderers;
        MaterialPropertyBlock mpb;
        LineRenderer lightningArcL;
        LineRenderer lightningArcR;
        LineRenderer skyBoltL;
        LineRenderer skyBoltR;
        Light hazardLight;

        public Phase CurrentPhase => useCycle ? currentPhase : Phase.Active;

        void Awake()
        {
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
            hazardLight = GetComponentInChildren<Light>();
            ConfigureDefaultsByTier();
        }

        public void ConfigureDefaultsByTier()
        {
            useCycle = true;
            hitCooldown = 3.8f;
            postImmobilizeImmunity = 3.5f;

            switch (tier)
            {
                case 1: // 第2重 石林天阶 · 断崖落石
                    effectType = StatusType.Fall;
                    displayName = "断崖落石";
                    instantDamage = 14f;
                    damagePerSecond = 0f;
                    immobilizeDuration = 0.45f;
                    duration = 1.6f;
                    moveMultiplier = 0.82f;
                    dormantTime = 2.2f;
                    warningTime = 1.0f;
                    activeTime = 0.80f;
                    warningEmission = new Color(0.95f, 0.72f, 0.25f);
                    activeEmission = new Color(1.00f, 0.45f, 0.15f);
                    break;

                case 3: // 第4重 炽焰火山 · 临崖火缝
                    effectType = StatusType.Burn;
                    displayName = "熔岩火缝";
                    instantDamage = 12f;
                    damagePerSecond = 4.5f;
                    immobilizeDuration = 0.25f;
                    duration = 2.8f;
                    moveMultiplier = 0.88f;
                    dormantTime = 2.2f;
                    warningTime = 1.0f;
                    activeTime = 0.90f;
                    warningEmission = new Color(1.00f, 0.48f, 0.08f);
                    activeEmission = new Color(1.00f, 0.22f, 0.02f);
                    break;

                case 4: // 第5重 冰晶雪峰 · 雪墙寒霜冰簇（周期爆发，不再常驻永冻！）
                    effectType = StatusType.Freeze;
                    displayName = "寒霜冰簇";
                    instantDamage = 10f;
                    damagePerSecond = 2f;
                    immobilizeDuration = 1.05f;
                    duration = 2.6f;
                    moveMultiplier = 0.68f;
                    dormantTime = 2.5f;
                    warningTime = 1.05f;
                    activeTime = 0.85f;
                    warningEmission = new Color(0.38f, 0.85f, 1.00f);
                    activeEmission = new Color(0.60f, 0.96f, 1.00f);
                    break;

                case 5: // 第6重 雷暴紫电 · 双柱引雷阵
                    effectType = StatusType.Shock;
                    displayName = "紫电引雷阵";
                    instantDamage = 16f;
                    damagePerSecond = 2.5f;
                    immobilizeDuration = 1.0f;
                    duration = 2.4f;
                    moveMultiplier = 0.74f;
                    dormantTime = 2.4f;
                    warningTime = 1.15f;
                    activeTime = 0.75f;
                    warningEmission = new Color(0.68f, 0.36f, 1.00f);
                    activeEmission = new Color(0.92f, 0.65f, 1.00f);
                    break;

                case 6: // 第7重 巨树森林 · 盘根棘藤
                    effectType = StatusType.Entangle;
                    displayName = "盘根棘藤";
                    instantDamage = 10f;
                    damagePerSecond = 3.5f;
                    immobilizeDuration = 1.1f;
                    duration = 2.5f;
                    moveMultiplier = 0.68f;
                    dormantTime = 2.5f;
                    warningTime = 1.0f;
                    activeTime = 0.95f;
                    warningEmission = new Color(0.42f, 0.95f, 0.28f);
                    activeEmission = new Color(0.65f, 1.00f, 0.32f);
                    break;
            }
        }

        void Update()
        {
            if (!active) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;

            if (!useCycle)
            {
                currentPhase = Phase.Active;
                UpdateVisuals(1f);
                return;
            }

            float total = Mathf.Max(0.5f, dormantTime + warningTime + activeTime);
            cycleClock += Time.deltaTime;
            if (cycleClock >= total)
            {
                cycleClock -= total;
                currentCycleIndex++;
            }

            if (cycleClock < dormantTime)
            {
                currentPhase = Phase.Dormant;
                UpdateVisuals(0.12f);
            }
            else if (cycleClock < dormantTime + warningTime)
            {
                currentPhase = Phase.Warning;
                float u = (cycleClock - dormantTime) / Mathf.Max(0.05f, warningTime);
                float pulse = 0.45f + 0.55f * Mathf.Sin(u * Mathf.PI * 6f);
                UpdateVisuals(0.45f + 0.95f * u * pulse);
            }
            else
            {
                currentPhase = Phase.Active;
                float u = (cycleClock - dormantTime - warningTime) / Mathf.Max(0.05f, activeTime);
                UpdateVisuals(1.8f + 0.7f * Mathf.Sin(u * Mathf.PI));
            }
        }

        void UpdateVisuals(float intensity)
        {
            if (cachedRenderers != null && mpb != null)
            {
                Color emit = (currentPhase == Phase.Active ? activeEmission : warningEmission) * intensity;
                for (int i = 0; i < cachedRenderers.Length; i++)
                {
                    var r = cachedRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", emit);
                    r.SetPropertyBlock(mpb);
                }
            }

            if (hazardLight != null)
            {
                hazardLight.intensity = intensity * 2.2f;
            }

            // 第6重：天雷先劈中双柱顶 -> 紫电沿双柱导入地面铜纹法阵
            if (effectType == StatusType.Shock)
            {
                UpdateThunderArcs();
            }
        }

        void UpdateThunderArcs()
        {
            bool showWarn = currentPhase == Phase.Warning;
            bool showStrike = currentPhase == Phase.Active;
            if (!showWarn && !showStrike)
            {
                SetArcEnabled(lightningArcL, false);
                SetArcEnabled(lightningArcR, false);
                SetArcEnabled(skyBoltL, false);
                SetArcEnabled(skyBoltR, false);
                return;
            }

            if (lightningArcL == null) lightningArcL = CreateArcRenderer("ThunderArc_L", new Color(0.84f, 0.52f, 1f, 0.95f));
            if (lightningArcR == null) lightningArcR = CreateArcRenderer("ThunderArc_R", new Color(0.84f, 0.52f, 1f, 0.95f));
            if (skyBoltL == null) skyBoltL = CreateArcRenderer("SkyBolt_L", new Color(0.95f, 0.85f, 1f, 0.95f));
            if (skyBoltR == null) skyBoltR = CreateArcRenderer("SkyBolt_R", new Color(0.95f, 0.85f, 1f, 0.95f));

            Vector3 topL = transform.position + new Vector3(-3.65f, 5.5f, 0f);
            Vector3 topR = transform.position + new Vector3(3.65f, 5.5f, 0f);
            Vector3 skyL = topL + new Vector3(-2.5f, 18.0f, 1.5f);
            Vector3 skyR = topR + new Vector3(2.5f, 18.0f, 1.5f);
            Vector3 center = transform.position + Vector3.up * 0.18f;

            // 预警期：天雷闪击柱顶，细电弧从柱顶汇向地面；爆发期：粗电弧直轰地面法阵
            float skyW = showStrike ? 0.24f : 0.11f;
            float groundW = showStrike ? 0.26f : 0.08f;
            DrawJaggedArc(skyBoltL, skyL, topL, skyW);
            DrawJaggedArc(skyBoltR, skyR, topR, skyW);
            DrawJaggedArc(lightningArcL, topL, center, groundW);
            DrawJaggedArc(lightningArcR, topR, center, groundW);
        }

        static void SetArcEnabled(LineRenderer lr, bool on)
        {
            if (lr != null) lr.enabled = on;
        }

        LineRenderer CreateArcRenderer(string arcName, Color col)
        {
            var go = new GameObject(arcName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 8;
            lr.useWorldSpace = true;
            var sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                lr.material = new Material(sh);
                lr.material.color = col;
            }
            return lr;
        }

        void DrawJaggedArc(LineRenderer lr, Vector3 start, Vector3 end, float width)
        {
            if (lr == null) return;
            lr.enabled = true;
            lr.startWidth = width;
            lr.endWidth = width * 0.6f;
            int n = lr.positionCount;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(start, end, t);
                if (i > 0 && i < n - 1)
                {
                    p += new Vector3(
                        Mathf.Sin(Time.time * 43f + i * 2.3f) * 0.36f,
                        Mathf.Cos(Time.time * 37f + i * 1.9f) * 0.22f,
                        Mathf.Sin(Time.time * 51f + i * 3.1f) * 0.36f);
                }
                lr.SetPosition(i, p);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            TryAffectPlayer(other);
        }

        void OnTriggerStay(Collider other)
        {
            TryAffectPlayer(other);
        }

        void TryAffectPlayer(Collider other)
        {
            if (!active) return;
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;
            if (useCycle && currentPhase != Phase.Active) return;
            if (useCycle && lastHitCycleIndex == currentCycleIndex) return;
            if (Time.time < nextHitAllowedTime) return;

            var player = other.GetComponentInParent<TravelController>();
            if (player == null) return;

            lastHitCycleIndex = currentCycleIndex;
            nextHitAllowedTime = Time.time + Mathf.Max(2.5f, hitCooldown);

            // 1. 直接扣血
            var dmg = player.GetComponent<Damageable>();
            if (dmg != null && dmg.IsAlive && instantDamage > 0f)
            {
                Vector3 kb = (effectType == StatusType.Fall) ? new Vector3(3.5f, 2f, -2f) : Vector3.zero;
                dmg.TakeDamage(new DamageInfo(
                    instantDamage,
                    player.transform.position + Vector3.up * 0.9f,
                    kb,
                    gameObject,
                    effectType == StatusType.Shock || effectType == StatusType.Fall));
            }

            // 2. 短暂定身（附带 3.5 秒脱困免疫保护，确保定完能自由跑开）
            bool rootedNow = false;
            if (immobilizeDuration > 0.05f)
            {
                rootedNow = player.FreezeMovement(immobilizeDuration, postImmobilizeImmunity);
            }

            // 3. 持续状态（灼烧 DOT / 寒霜减速 / 缠绕流血）
            var status = player.GetComponent<RealmStatus>();
            if (status == null) status = player.gameObject.AddComponent<RealmStatus>();
            if (status.ApplyDamage == null && dmg != null)
            {
                GameObject src = gameObject;
                status.ApplyDamage = amount =>
                {
                    if (dmg != null && dmg.IsAlive)
                    {
                        dmg.TakeDamage(new DamageInfo(
                            amount,
                            player.transform.position + Vector3.up * 0.9f,
                            Vector3.zero,
                            src != null ? src : null,
                            false,
                            true));
                    }
                };
            }
            status.Apply(effectType, stacks, duration, damagePerSecond, moveMultiplier, displayName);

            // 4. 屏幕反馈提示
            string ctrlTag = rootedNow
                ? (immobilizeDuration >= 0.7f ? "定身 " + immobilizeDuration.ToString("F1") + "s" : "受创硬直")
                : "灼伤/受创";
            Toast.Show("【" + (string.IsNullOrEmpty(displayName) ? "天阶机关" : displayName) + "】 " +
                       ctrlTag + "  -" + Mathf.RoundToInt(instantDamage) + " HP", 1.5f);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
