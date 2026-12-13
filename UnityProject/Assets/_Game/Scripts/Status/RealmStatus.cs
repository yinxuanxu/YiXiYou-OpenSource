using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// B1：角色状态容器。支持冰冻 / 灼烧 / 雷击 / 缠绕 / 落石五类，
    /// 层数上限 3，同类型叠加只刷新时间并加层（不新建计时器）。
    /// 伤害通过 ApplyDamage 委托外抛，避免与既有 Damageable 的具体 API 耦合。
    /// </summary>
    public class RealmStatus : MonoBehaviour
    {
        [Header("规则")]
        [Range(1, 5)] public int maxStacks = 3;

        const float DotTickInterval = 0.55f;

        readonly Dictionary<StatusType, StatusInstance> active = new Dictionary<StatusType, StatusInstance>();
        float dotTimer;
        float dotAccum;

        /// <summary>UI 订阅用</summary>
        public event Action OnStatusChanged;

        /// <summary>由外部注入的伤害结算入口（B3 接 Damageable）</summary>
        public Action<float> ApplyDamage;

        public int Count { get { return active.Count; } }

        /// <summary>移速倍率：所有状态的 moveMultiplier 相乘后不低于 0.2</summary>
        public float MoveMultiplier
        {
            get
            {
                float v = 1f;
                foreach (var s in active.Values) v *= Mathf.Pow(s.moveMultiplier, s.stacks);
                return Mathf.Max(0.2f, v);
            }
        }

        /// <summary>承伤倍率：存在破甲（Sunder）状态时受击伤害提升 20%。</summary>
        public float IncomingDamageMultiplier
        {
            get { return active.ContainsKey(StatusType.Sunder) ? 1.20f : 1f; }
        }

        public static string GetDisplayName(StatusType type)
        {
            switch (type)
            {
                case StatusType.Freeze: return "冻伤";
                case StatusType.Burn: return "灼伤";
                case StatusType.Shock: return "感电";
                case StatusType.Entangle: return "棘毒";
                case StatusType.Fall: return "震荡";
                case StatusType.Sunder: return "破甲";
                case StatusType.ManaDrain: return "蚀灵";
                default: return type.ToString();
            }
        }

        public static Color GetDisplayColor(StatusType type)
        {
            switch (type)
            {
                case StatusType.Freeze: return new Color(0.45f, 0.88f, 1.00f);
                case StatusType.Burn: return new Color(1.00f, 0.45f, 0.16f);
                case StatusType.Shock: return new Color(0.78f, 0.48f, 1.00f);
                case StatusType.Entangle: return new Color(0.42f, 0.92f, 0.36f);
                case StatusType.Fall: return new Color(0.92f, 0.72f, 0.34f);
                case StatusType.Sunder: return new Color(0.96f, 0.32f, 0.36f);
                case StatusType.ManaDrain: return new Color(0.36f, 0.86f, 0.92f);
                default: return Color.white;
            }
        }

        public void Apply(StatusType type, int stacks, float duration,
                          float dpsPerStack, float moveMultiplier, string source)
        {
            if (active.TryGetValue(type, out var s))
            {
                s.stacks = Mathf.Min(maxStacks, s.stacks + Mathf.Max(1, stacks));
                s.remaining = Mathf.Max(s.remaining, duration);
                s.dpsPerStack = Mathf.Max(s.dpsPerStack, dpsPerStack);
                s.moveMultiplier = Mathf.Min(s.moveMultiplier, moveMultiplier);
                s.source = source;
            }
            else
            {
                active[type] = new StatusInstance(type, Mathf.Min(maxStacks, Mathf.Max(1, stacks)),
                                                  duration, dpsPerStack, moveMultiplier, source);
            }
            OnStatusChanged?.Invoke();
        }

        public void Remove(StatusType type)
        {
            if (active.Remove(type)) OnStatusChanged?.Invoke();
        }

        public void Clear()
        {
            active.Clear();
            dotTimer = 0f;
            dotAccum = 0f;
            OnStatusChanged?.Invoke();
        }

        public bool TryGet(StatusType type, out StatusInstance s) { return active.TryGetValue(type, out s); }

        public IEnumerable<StatusInstance> All { get { return active.Values; } }

        void Update() { Tick(Time.deltaTime); }

        /// <summary>可手动推进，供编辑器冒烟测试使用。</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f || active.Count == 0) return;
            var expired = new List<StatusType>();
            float total = 0f;
            foreach (var kv in active)
            {
                var s = kv.Value;
                s.remaining -= dt;
                total += s.dpsPerStack * s.stacks * Mathf.Min(dt, Mathf.Max(0f, s.remaining + dt));
                if (s.remaining <= 0f) expired.Add(kv.Key);
            }
            dotAccum += total;
            dotTimer += dt;
            bool allExpiring = expired.Count == active.Count;
            if (dotAccum > 0f && ApplyDamage != null
                && (dotTimer >= DotTickInterval || (allExpiring && dotAccum >= 0.4f)))
            {
                float dmg = dotAccum;
                dotAccum = 0f;
                dotTimer = 0f;
                ApplyDamage(dmg);
            }
            if (expired.Count > 0)
            {
                foreach (var t in expired) active.Remove(t);
                if (active.Count == 0)
                {
                    dotTimer = 0f;
                    dotAccum = 0f;
                }
                OnStatusChanged?.Invoke();
            }
        }
    }
}
