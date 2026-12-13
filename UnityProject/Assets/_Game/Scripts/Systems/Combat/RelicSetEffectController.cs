using UnityEngine;
using Zaomeng.Systems.Abilities;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Map;

namespace Zaomeng.Systems.Combat
{
    /// <summary>
    /// 九重天阶梯装备掉落、隐藏秘境异兽特殊遗珍 & 六大套装运行时共鸣驱动器：
    /// - 按九重天 1–9 重阶梯掉落 5 套九重天成体系披挂（凡品初始云纹 → 玄铁战衣 → 玄金云龙甲 → 炽焰赤金甲 → 镇岳玄铜重甲），
    ///   绝不提前产出东海/天庭神珍【四海大圣披挂】；
    /// - 实时驱动穿戴中的特殊装备词条与【镇岳玄铜重甲 / 炽焰赤金甲 / 玄金云龙甲】套装共鸣。
    /// </summary>
    public sealed class RelicSetEffectController : MonoBehaviour
    {
        public static RelicSetEffectController Instance { get; private set; }

        Damageable playerHealth;
        ManaPool playerMana;
        Motor3D playerMotor;
        float emberCounterReadyAt;
        float thunderStrikeReadyAt;
        float fourSetProcReadyAt;
        float sovereignGuardReadyAt;
        float phantomDashReadyAt;
        float phantomCritUntil;
        bool wasDashing;
        int regularKillCounter;

        static readonly int[] Tier1BaselineLoadout = { 11, 21, 50, 60, 31 };          // 开局默认穿戴的现役原模 5 件（素发无冠）
        static readonly int[] Tier1DropPool = { 11, 21, 50, 60, 31 };                 // 1-2重：凡品【初始云纹行装】5件（仅作补缺/中品打磨）
        static readonly int[] Tier2IronPool = { 12, 22, 41, 51, 61, 32 };             // 3-4重：精良前段【玄铁战衣】6件（含首顶玄铁凤翅短翎冠）
        static readonly int[] Tier2ObsidianPool = { 521, 522, 523, 524, 525, 526 };   // 5-6重：精良高段【玄金云龙甲】6件
        static readonly int[] Tier3FlamePool = { 506, 501, 502, 503, 504, 505 };      // 7-8重：仙品【炽焰赤金甲】6件
        static readonly int[] Tier3BronzePeakPool = { 511, 512, 513, 514, 515, 516 }; // 第9重：仙品巅峰【镇岳玄铜重甲】6件

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            Inventory.TemporaryCritBonus = 0f;
        }

        void Awake()
        {
            Instance = this;
        }

        float baseCloudGroundRegen = -1f;

        void OnEnable()
        {
            Instance = this;
            CombatEventBus.OnEnemyDefeated += OnAnyEnemyDefeated;
            ImmobilizeAbility.TargetImmobilized += OnTargetImmobilized;
            IronBodyAbility.PerfectParryTriggered += OnPerfectParry;
            EnsureDefaultBaselineEquipped();
            BindPlayer();
        }

        /// <summary>
        /// 玩家首次进入游戏（六槽全空且行囊尚无初始凡品）时，自动将现役猴哥原模所穿的
        /// 凡品【初始云纹行装】5 件（赤木棍 / 云纹袍 / 铜皮护腕 / 玄革长靴 / 青玉云璧，素发无冠）穿戴到位。
        /// </summary>
        static void EnsureDefaultBaselineEquipped()
        {
            Inventory.EnsureLoaded();
            if (Inventory.WeaponId != 0 || Inventory.ArmorId != 0 || Inventory.HelmId != 0
                || Inventory.BracerId != 0 || Inventory.BootsId != 0 || Inventory.CharmId != 0)
                return;

            // 若行囊里已有任意装备（例如玩家主动卸下），不强行补发重复初始装
            for (int i = 0; i < Inventory.Slots.Length; i++)
            {
                var slot = Inventory.Slots[i];
                if (slot != null && slot.id != 0 && slot.count > 0)
                {
                    var d = ItemDb.Get(slot.id);
                    if (d != null && ItemDb.IsEquipment(d.type)) return;
                }
            }

            // 直接穿戴现役原模 5 件初始云纹行装，保持头冠位为空（素发无冠）
            Inventory.WeaponId = 11;
            Inventory.ArmorId = 21;
            Inventory.BracerId = 50;
            Inventory.BootsId = 60;
            Inventory.CharmId = 31;
            Inventory.Save();
            Inventory.Changed?.Invoke();
            var player = GameObject.Find("Player");
            if (player != null) player.GetComponent<PlayerStats>()?.Refresh();
        }

        void OnDisable()
        {
            CombatEventBus.OnEnemyDefeated -= OnAnyEnemyDefeated;
            ImmobilizeAbility.TargetImmobilized -= OnTargetImmobilized;
            IronBodyAbility.PerfectParryTriggered -= OnPerfectParry;
            UnbindPlayer();
        }

        void OnPerfectParry(Vector3 impactPt)
        {
            // 【镇岳玄铜重甲 · 四件铜身反震】：[T] 铜头铁臂完美弹反额外回复 18% 气血与 16 法力
            if (Inventory.GetSetEquippedCount(ItemDb.SetBronzeGuard) >= 4 && playerHealth != null && playerHealth.IsAlive)
            {
                playerHealth.Heal(playerHealth.maxHealth * 0.18f);
                if (playerMana != null) playerMana.Restore(16f);
                Toast.Show("【镇岳玄铜重甲 · 铜身反震】气血回涌 +18% · 灵力 +16！", 1.9f);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UnbindPlayer();
        }

        void BindPlayer()
        {
            UnbindPlayer();
            var tc = FindObjectOfType<TravelController>();
            if (tc == null) return;
            playerHealth = tc.GetComponent<Damageable>();
            playerMana = tc.GetComponent<ManaPool>();
            playerMotor = tc.GetComponent<Motor3D>();
            wasDashing = playerMotor != null && playerMotor.IsDashing;
            if (playerHealth != null)
                playerHealth.Damaged += OnPlayerDamaged;
        }

        void UnbindPlayer()
        {
            if (playerHealth != null)
                playerHealth.Damaged -= OnPlayerDamaged;
            playerHealth = null;
            playerMana = null;
            playerMotor = null;
            Inventory.TemporaryCritBonus = 0f;
        }

        void Update()
        {
            if (playerHealth == null) BindPlayer();

            // 【赤金凤翅长翎冠 · 幻焰瞬步】：施展缩地神行后 4.5 秒内暴击锐增 +22% 并回复 12 点法力
            if (playerMotor != null)
            {
                bool dashingNow = playerMotor.IsDashing;
                if (dashingNow && !wasDashing && Inventory.HasSpecialEffect("FX_FOX_PHANTOM") && Time.time >= phantomDashReadyAt)
                {
                    phantomDashReadyAt = Time.time + 4.0f;
                    phantomCritUntil = Time.time + 4.5f;
                    if (playerMana != null) playerMana.Restore(12f);
                    Toast.Show("【赤金凤翅长翎冠 · 幻焰瞬步】暴击 +22% · 灵力 +12！", 1.7f);
                }
                wasDashing = dashingNow;
            }
            Inventory.TemporaryCritBonus = (Time.time < phantomCritUntil && Inventory.HasSpecialEffect("FX_FOX_PHANTOM")) ? 0.22f : 0f;

            // 【赤金踏焰战靴 / 藕丝步云履】御风踏焰：筋斗云云力回复 +35%
            var cloud = CloudSomersaultController.Instance;
            if (cloud != null)
            {
                if (baseCloudGroundRegen < 0f) baseCloudGroundRegen = cloud.groundRegenPerSec;
                cloud.groundRegenPerSec = Inventory.HasSpecialEffect("FX_FROST_CLOUD")
                    ? baseCloudGroundRegen * 1.35f
                    : baseCloudGroundRegen;
            }
        }

        void OnPlayerDamaged(DamageInfo info)
        {
            if (playerHealth == null || !playerHealth.IsAlive) return;

            // 【锁子黄金甲】金锁护体：气血低于 35% 时立即触发金钟回血 18%（每 25 秒一次）
            if (Inventory.HasSpecialEffect("FX_SOVEREIGN_GUARD")
                && Time.time >= sovereignGuardReadyAt
                && playerHealth.HealthPercent <= 0.35f)
            {
                sovereignGuardReadyAt = Time.time + 25f;
                playerHealth.Heal(playerHealth.maxHealth * 0.18f);
                Sfx.Unlock();
                Toast.Show("【锁子黄金甲】金锁护体 · 绝境回春！", 2.2f);
            }

            // 【炽焰赤金羽鳞甲】兆火焚羽：受击时向周围 5.5m 迸射赤焰余烬反击
            if (!Inventory.HasSpecialEffect("FX_BIFANG_EMBER") || Time.time < emberCounterReadyAt)
                return;

            emberCounterReadyAt = Time.time + 4.0f;
            Vector3 center = playerHealth.transform.position;
            var all = MythEnemyBase.ActiveEnemies;
            int hitCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var enemy = all[i];
                if (enemy == null || enemy.IsDead) continue;
                if (Vector3.Distance(center, enemy.transform.position) <= 5.5f)
                {
                    if (enemy.Health != null)
                    {
                        enemy.Health.TakeDamage(new DamageInfo
                        {
                            amount = 24f,
                            heavy = false,
                            isDot = true,
                            hitPoint = enemy.transform.position + Vector3.up * 1.1f
                        });
                        hitCount++;
                    }
                }
            }
            if (hitCount > 0)
            {
                Sfx.Hit(0.65f);
                Toast.Show($"【炽焰赤金羽鳞甲】兆火反噬 · 灼伤 {hitCount} 名妖邪", 1.8f);
            }
        }

        void OnTargetImmobilized(MythEnemyBase target, float dur)
        {
            if (target == null || target.IsDead) return;
            // 【赤金雷火臂铠】九霄引雷：施展定身法瞬间引落一道天雷追加雷伤
            if (!Inventory.HasSpecialEffect("FX_KUI_THUNDER") || Time.time < thunderStrikeReadyAt)
                return;

            thunderStrikeReadyAt = Time.time + 3.5f;
            if (target.Health != null)
            {
                float dmg = target.Health.maxHealth * 0.08f + 22f;
                target.Health.TakeDamage(new DamageInfo
                {
                    amount = Mathf.Min(dmg, 120f),
                    heavy = false,
                    isDot = true,
                    hitPoint = target.transform.position + Vector3.up * 1.4f
                });
                CombatFeelJuice.TriggerLightHit(Vector3.down);
                Toast.Show($"【赤金雷火臂铠】九霄引雷 · 追加天雷打击", 1.7f);
            }
        }

        void OnAnyEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            // 1. 隐藏秘境异兽 & 第九重巨灵神专属遗珍掉落
            int rewardItemId = ResolveBossSpecialDrop(monsterId, isBoss);
            if (rewardItemId > 0 && !Inventory.HasItemAnywhere(rewardItemId))
            {
                if (Inventory.Add(rewardItemId, 1))
                {
                    var def = ItemDb.Get(rewardItemId);
                    Sfx.Unlock();
                    Toast.Show($"秘境伏诛 · 获特殊遗珍【{(def != null ? def.name : "")}】！按 B 查看套装与特效", 3.6f);
                }
            }
            else if (rewardItemId == 0)
            {
                // 1b. 普通妖邪按九重天 1–9 重阶梯掉落对应套装装备与灵材
                AwardTierScaledNormalDrop();
            }

            // 2. 【炽焰赤金甲】四件共鸣：斩杀妖邪回复 12% 气血并回复 18 法力
            if (Inventory.GetSetEquippedCount(ItemDb.SetFlameMyth) >= 4 && Time.time >= fourSetProcReadyAt)
            {
                fourSetProcReadyAt = Time.time + 3.0f;
                if (playerHealth != null && playerHealth.IsAlive)
                    playerHealth.Heal(playerHealth.maxHealth * 0.12f);
                if (playerMana != null)
                    playerMana.Restore(18f);
                Toast.Show("【炽焰赤金甲 · 炽焰共鸣】气血与灵力回涌！", 1.8f);
            }
            // 3. 【玄金云龙甲四件 / 潜龙回灵 / 镇岳沉雷 / 断斧镇岳 / 玄铁战衣四件】：击杀回蓝
            else if (Inventory.GetSetEquippedCount(ItemDb.SetObsidianDragon) >= 4
                  || Inventory.HasSpecialEffect("FX_JADE_FLOW"))
            {
                if (playerMana != null) playerMana.Restore(15f);
            }
            else if (Inventory.HasSpecialEffect("FX_JIANMU_FLOW")
                  || Inventory.HasSpecialEffect("FX_JULINGSHEN_SEAL")
                  || Inventory.GetSetEquippedCount(ItemDb.SetKunlunIron) >= 4
                  || Inventory.GetSetEquippedCount(ItemDb.SetBronzeGuard) >= 4
                  || Inventory.GetSetEquippedCount(ItemDb.SetDasheng) >= 4)
            {
                if (playerMana != null) playerMana.Restore(12f);
            }
        }

        void AwardTierScaledNormalDrop()
        {
            regularKillCounter++;
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            int ord = tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1;

            // 每次击杀必有几率掉对应重位的打磨/淬炼灵材
            int matId = ord <= 3 ? 91 : (ord <= 5 ? 201 : (ord <= 7 ? 202 : 203));
            if (regularKillCounter % 2 == 1)
                Inventory.Add(matId, 1);

            // 每 2 只常驻怪按 1–9 重严丝合缝掉落 5 套九重天装备（严禁提前产出神珍）
            if (regularKillCounter % 2 != 0) return;

            int dropGearId = 0;
            if (ord <= 2)
            {
                int baseId = PickFirstMissing(Tier1DropPool);
                if (baseId > 0) dropGearId = ItemDb.MakeGradedId(baseId, ord - 1); // 1重下品, 2重中品
            }
            else if (ord <= 4)
            {
                int baseId = PickFirstMissing(Tier2IronPool);
                if (baseId > 0) dropGearId = ItemDb.MakeGradedId(baseId, ord - 3); // 3重下品, 4重中品
            }
            else if (ord <= 6)
            {
                int baseId = PickFirstMissing(Tier2ObsidianPool);
                if (baseId > 0) dropGearId = ItemDb.MakeGradedId(baseId, Mathf.Clamp(ord - 4, 1, 2)); // 5重中品, 6重上品【玄金云龙甲】
            }
            else if (ord <= 8)
            {
                int baseId = PickFirstMissing(Tier3FlamePool);
                if (baseId > 0) dropGearId = ItemDb.MakeGradedId(baseId, Mathf.Clamp(ord - 7, 0, 1)); // 7-8重 仙品【炽焰赤金甲】
            }
            else
            {
                int baseId = PickFirstMissing(Tier3BronzePeakPool);
                if (baseId > 0) dropGearId = ItemDb.MakeGradedId(baseId, 2); // 第9重 仙品·上品【镇岳玄铜重甲】巅峰！
            }

            if (dropGearId > 0 && Inventory.Add(dropGearId, 1))
            {
                var def = ItemDb.Get(dropGearId);
                if (def != null)
                    Toast.Show($"拾获【{def.name}】（{ItemDb.FullQualityLabel(dropGearId)}） · 按 B 择优选装", 2.6f);
            }
        }

        static int PickFirstMissing(int[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
                if (!Inventory.HasItemAnywhere(pool[i])) return pool[i];
            return 0;
        }

        static int ResolveBossSpecialDrop(string monsterId, bool isBoss)
        {
            string id = (monsterId ?? "").ToUpperInvariant();
            // 严格匹配四大偏路隐藏 Boss 与第九重终局 Boss（绝不误把普通小怪 MON_QINYUAN / MON_TULOU 当作隐藏 Boss！）
            if (id == "MON_QINYUAN_MATRIARCH" || id.Contains("MATRIARCH") || id.Contains("NINE_TAIL") || id.Contains("FOX_BOSS"))
                return ItemDb.MakeGradedId(501, 0); // 仙品·下品 赤金凤翅长翎冠（玄尾钦原王）
            if (id == "MON_BIFANG_WARDEN" || id.Contains("BIFANG"))
                return ItemDb.MakeGradedId(502, 1); // 仙品·中品 炽焰赤金羽鳞甲（毕方影）
            if (id == "MON_KUI_THUNDER" || id.Contains("KUI_"))
                return ItemDb.MakeGradedId(503, 1); // 仙品·中品 赤金雷火臂铠（夔影）
            if (id == "MON_TULOU_ALPHA" || id.Contains("TULOU_ALPHA"))
                return ItemDb.MakeGradedId(504, 0); // 仙品·下品 赤金踏焰战靴（苍角土蝼首）
            if (id == "MON_JULINGSHEN_BOSS" || id.Contains("JULINGSHEN"))
                return ItemDb.MakeGradedId(516, 2); // 仙品·上品 镇岳断斧铜符（第九重终局 Boss 巨灵神！）
            if (isBoss) return ItemDb.MakeGradedId(504, 0);
            return 0;
        }
    }
}
