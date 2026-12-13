using UnityEngine;

namespace Zaomeng
{
    /// <summary>一次伤害的完整描述，攻击方填，受击方读。</summary>
    public struct DamageInfo
    {
        public float amount;        // 伤害数值
        public Vector3 hitPoint;    // 命中点，用于飘字与特效
        public Vector3 knockback;   // 击退向量
        public GameObject source;   // 伤害来源
        public bool heavy;          // 重击：更长硬直、更强震屏
        public bool isDot;          // 持续伤害（DOT）：不触发完整无敌帧、连击打断与全屏受击震屏

        public DamageInfo(float amount, Vector3 hitPoint, Vector3 knockback, GameObject source, bool heavy = false, bool isDot = false)
        {
            this.amount = amount;
            this.hitPoint = hitPoint;
            this.knockback = knockback;
            this.source = source;
            this.heavy = heavy;
            this.isDot = isDot;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(DamageInfo info);
    }
}
