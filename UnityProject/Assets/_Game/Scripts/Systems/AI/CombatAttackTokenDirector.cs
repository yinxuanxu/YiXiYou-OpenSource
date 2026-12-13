using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 《忆西游》3A 群战「攻击令牌（Attack Token）」协同导演（对标《战神》《黑神话》《只狼》群殴节奏）：
    /// - 限制同时发起主动攻击的非 Boss 敌怪数量（近战上限 2、远程上限 1），彻底杜绝 3–4 只天兵/异兽同帧无解合击；
    /// - Boss 与 1v1 单挑自动直通零延迟；未抢到令牌的敌怪在侧翼游走威慑（按稳定实例奇偶分配左/右包抄方向）；
    /// - 敌怪被破防、击杀、脱战、禁用或租约超时后自动回收令牌，零每帧 GC。
    /// </summary>
    public sealed class CombatAttackTokenDirector : MonoBehaviour
    {
        public static CombatAttackTokenDirector Instance { get; private set; }

        public const int MaxMeleeTokens = 2;
        public const int MaxRangedTokens = 1;

        struct TokenLease
        {
            public MythEnemyBase owner;
            public bool isRanged;
            public float expiresAt;
        }

        readonly List<TokenLease> activeLeases = new List<TokenLease>(8);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static CombatAttackTokenDirector EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CombatAttackTokenDirector>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CombatAttackTokenDirector>();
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
            activeLeases.Clear();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            PruneInvalidLeases();
        }

        /// <summary>尝试为敌怪申请一次进攻令牌；Boss 与单挑状态直接放行，群战超出上限时返回 false 使其侧翼游走伺机。</summary>
        public static bool TryAcquireToken(MythEnemyBase enemy, bool isRanged, float leaseSec = 1.85f)
        {
            if (enemy == null || enemy.IsDead || enemy.IsStaggered) return false;
            if (enemy.IsBoss) return true;

            // 1v1 单挑直接放行，保持丝滑对决压迫感
            if (CountEngagedNonBossEnemies() <= 1) return true;

            var inst = EnsureExists();
            return inst.TryAcquireInternal(enemy, isRanged, leaseSec);
        }

        public static void ReleaseToken(MythEnemyBase enemy)
        {
            if (Instance == null || enemy == null) return;
            var list = Instance.activeLeases;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].owner == enemy)
                    list.RemoveAt(i);
            }
        }

        public static bool HasToken(MythEnemyBase enemy)
        {
            if (Instance == null || enemy == null) return false;
            float now = Time.time;
            var list = Instance.activeLeases;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].owner == enemy && list[i].expiresAt > now)
                    return true;
            }
            return false;
        }

        public static float GetStableFlankSign(MythEnemyBase enemy)
        {
            if (enemy == null) return 1f;
            return (enemy.GetInstanceID() & 1) == 0 ? 1f : -1f;
        }

        static int CountEngagedNonBossEnemies()
        {
            var all = MythEnemyBase.ActiveEnemies;
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e != null && !e.IsDead && e.IsEngaged && !e.IsBoss)
                    count++;
            }
            return count;
        }

        bool TryAcquireInternal(MythEnemyBase enemy, bool isRanged, float leaseSec)
        {
            PruneInvalidLeases();
            float now = Time.time;
            float expiry = now + Mathf.Clamp(leaseSec, 0.7f, 4.0f);

            int meleeCount = 0;
            int rangedCount = 0;
            for (int i = 0; i < activeLeases.Count; i++)
            {
                var lease = activeLeases[i];
                if (lease.owner == enemy)
                {
                    lease.expiresAt = expiry;
                    lease.isRanged = isRanged;
                    activeLeases[i] = lease;
                    return true;
                }
                if (lease.isRanged) rangedCount++;
                else meleeCount++;
            }

            int cap = isRanged ? MaxRangedTokens : MaxMeleeTokens;
            int cur = isRanged ? rangedCount : meleeCount;
            if (cur >= cap) return false;

            activeLeases.Add(new TokenLease
            {
                owner = enemy,
                isRanged = isRanged,
                expiresAt = expiry
            });
            return true;
        }

        void PruneInvalidLeases()
        {
            float now = Time.time;
            for (int i = activeLeases.Count - 1; i >= 0; i--)
            {
                var e = activeLeases[i].owner;
                if (e == null || e.IsDead || e.IsStaggered || !e.IsEngaged || activeLeases[i].expiresAt <= now)
                    activeLeases.RemoveAt(i);
            }
        }
    }
}
