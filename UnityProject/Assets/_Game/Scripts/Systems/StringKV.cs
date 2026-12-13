using System;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 通用 JSON 扩展键值对结构（100% 兼容 UnityEngine.JsonUtility，无第三方依赖）。
    /// 对齐 Assets/_Game/Resources/Data/NineHeaven/*.json 中的 ext 字段。
    /// </summary>
    [Serializable]
    public struct StringKV
    {
        public string key;
        public string value;
    }

    public static class StringKVExtensions
    {
        public static string GetValue(this StringKV[] list, string key, string fallback = "")
        {
            if (list == null || string.IsNullOrEmpty(key)) return fallback;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].key == key)
                    return list[i].value ?? fallback;
            }
            return fallback;
        }

        public static bool GetBool(this StringKV[] list, string key, bool fallback = false)
        {
            string v = list.GetValue(key, "");
            if (string.IsNullOrEmpty(v)) return fallback;
            return v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1";
        }
    }
}
