using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 法力池（蓝条）：技能不再靠冷却限制，而是各自消耗不同法力。
    /// 法力随时间恢复，命中敌人也能回一点（鼓励进攻）。
    /// </summary>
    public class ManaPool : MonoBehaviour
    {
        public float maxMana = 100f;
        [Tooltip("每秒自然回复")]
        public float regenPerSecond = 4f;
        [Tooltip("命中敌人时额外回复")]
        public float regenOnHit = 1.5f;
        [Tooltip("耗尽后要回到该值才能继续放技能（防止一有蓝就放空）")]
        public float castThreshold = 0f;

        public float Current { get; private set; }
        public float Max { get { return maxMana; } }
        public float Percent { get { return maxMana <= 0.01f ? 0f : Mathf.Clamp01(Current / maxMana); } }

        public System.Action Changed;

        void Awake()
        {
            Current = maxMana;
        }

        void Update()
        {
            if (Current < maxMana)
            {
                Current = Mathf.Min(maxMana, Current + regenPerSecond * Time.deltaTime);
                if (Changed != null) Changed();
            }
        }

        public bool Has(float cost)
        {
            return Current >= cost;
        }

        public bool TrySpend(float cost)
        {
            if (cost <= 0f) return true;
            if (Current < cost) return false;
            Current -= cost;
            if (Changed != null) Changed();
            return true;
        }

        /// <summary>强制削减一定法力（如受敌方蚀灵攻击），不足时归零。</summary>
        public float Drain(float amount)
        {
            if (amount <= 0f || Current <= 0f) return 0f;
            float taken = Mathf.Min(Current, amount);
            Current -= taken;
            if (Changed != null) Changed();
            return taken;
        }

        public void Restore(float amount)
        {
            Current = Mathf.Min(maxMana, Current + amount);
            if (Changed != null) Changed();
        }

        public void ClampCurrent()
        {
            if (Current > maxMana) Current = maxMana;
            if (Changed != null) Changed();
        }

        public void Refill()
        {
            Current = maxMana;
            if (Changed != null) Changed();
        }
    }
}
