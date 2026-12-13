using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 九重天关卡布局：所有系统共用的唯一坐标源。
    /// 想让每一重更长/更短，只改 LengthScale 一个值，几何、刷怪、检查点、
    /// 背景、氛围会自动同步。后续「按重数加环境玩法」用 TierAt(z) 判定区域。
    ///
    /// 坐标空间说明：FBX 沿 Z 拉长 LengthScale 倍，Y 按 MeshScaleY 同比放大，
    /// 坡度保持 TargetSlopeDeg（默认 13°，与原版一致），顶部高度随之抬升到约 90 米。
    /// </summary>
    public static class LevelLayout
    {
        public const int TierCount = 9;

        /// <summary>关卡相对原版的长度倍数。3 = 每一重约 45.5 米（原 16 米），约 9 秒 / 重。</summary>
        public const float LengthScale = 3f;

        /// <summary>拉长后要保持的坡度（度）。改这一个值，几何、刷怪、Boss、检查点自动重算。
        /// 上限约 45°（CharacterController slopeLimit=50°）。注意：角度越大，可见台阶被
        /// Y 缩放拉得越高，与隐形平滑坡道的穿插越明显。</summary>
        public static float TargetSlopeDeg = 25f;

        /// <summary>FBX 原生坐标：地府平台起点 / 天阶终点 / 顶部高度</summary>
        public const float NativeStartZ = -6.5f;
        public const float NativeEndZ = 130f;
        public const float NativeTopY = 30.05f;

        /// <summary>天阶终点到 Boss 圆盘中心的距离（不随缩放变）</summary>
        public const float ArenaGap = 16f;

        public static readonly string[] TierNames =
        {
            "云海浮岛", "石林天阶", "云台天宫", "炽焰火山", "冰晶雪峰",
            "雷暴紫电", "巨树森林", "天宫楼阁", "金顶神光"
        };

        /// <summary>缩放后地府平台起点 z</summary>
        public static float MeshStartZ { get { return NativeStartZ * LengthScale; } }
        /// <summary>缩放后天阶终点 z</summary>
        public const float StairDeckWidth = 5.6f;
        public static float StairEndZ { get { return NativeEndZ * LengthScale; } }
        /// <summary>Boss 圆盘中心 z</summary>
        public static float ArenaZ { get { return StairEndZ + ArenaGap; } }
        /// <summary>每一重的路程（米）</summary>
        public static float TierLength { get { return (StairEndZ - MeshStartZ) / TierCount; } }
        /// <summary>用于背景 / 氛围映射的总长</summary>
        public static float TotalLength { get { return StairEndZ; } }
        /// <summary>FBX 在 Z 方向拉伸的倍数</summary>
        public static float MeshScaleZ { get { return LengthScale; } }

        // 用属性而非 static readonly，保证 TargetSlopeDeg 改动后所有派生量立即跟着变
        static float SlopeTanValue { get { return Mathf.Tan(TargetSlopeDeg * Mathf.Deg2Rad); } }

        /// <summary>拉长后的实际坡度（度）</summary>
        public static float SlopeDeg { get { return TargetSlopeDeg; } }
        public static float SlopeTan { get { return SlopeTanValue; } }

        /// <summary>FBX 在 Y 方向也要同比放大，坡度才不会被拉平。
        /// 由「天阶终点的目标高度 ÷ FBX 原生顶部高度」反推，保证可见网格与碰撞坡道严格对齐。</summary>
        public static float MeshScaleY { get { return StairEndZ * SlopeTanValue / NativeTopY; } }

        /// <summary>拉长后 Boss 圆盘台面 / 天阶顶部的高度</summary>
        public static float TopY { get { return StairEndZ * SlopeTanValue; } }

        /// <summary>某个 z 处可站立表面的高度。z≤0 是地府平台段（台面 y=0），
        /// z>0 才是坡面；这样第 1 重的门/怪不会沉到平台下面。</summary>
        public static float Y(float z) { return z > 0f ? z * SlopeTanValue : 0f; }

        /// <summary>第 i 重（0..8）的起点 z</summary>
        public static float TierStart(int i) { return MeshStartZ + Mathf.Clamp(i, 0, TierCount - 1) * TierLength; }
        /// <summary>第 i 重的终点 z</summary>
        public static float TierEnd(int i) { return TierStart(i) + TierLength; }
        /// <summary>第 i 重的中段 z（放怪 / 放机关用）</summary>
        public static float TierCenter(int i) { return TierStart(i) + TierLength * 0.55f; }

        /// <summary>全程进度 0..1（起点为 0，天阶终点为 1）</summary>
        public static float Progress(float z)
        {
            return Mathf.Clamp01((z - MeshStartZ) / (StairEndZ - MeshStartZ));
        }

        /// <summary>连续重数 0..9：整数部分就是第几重，与 TierAt 严格一致。
        /// 背景换图、雾光、后续环境伤害都用它，避免"伤害先到、画面还没换"。</summary>
        public static float TierProgress(float z)
        {
            return Mathf.Clamp((z - MeshStartZ) / TierLength, 0f, TierCount);
        }

        /// <summary>当前 z 属于第几重（0..8）——后续环境伤害 / 刷怪判定入口</summary>
        public static int TierAt(float z)
        {
            return Mathf.Clamp(Mathf.FloorToInt(TierProgress(z)), 0, TierCount - 1);
        }
    }
}
