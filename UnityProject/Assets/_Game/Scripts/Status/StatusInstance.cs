using System;

namespace Zaomeng
{
    /// <summary>B1：单个状态实例的数据。</summary>
    [Serializable]
    public class StatusInstance
    {
        public StatusType type;
        public int stacks;
        public float remaining;
        public float dpsPerStack;
        public float moveMultiplier;
        public string source;

        public StatusInstance(StatusType t, int s, float dur, float dps, float mul, string src)
        {
            type = t; stacks = s; remaining = dur;
            dpsPerStack = dps; moveMultiplier = mul; source = src;
        }
    }
}
