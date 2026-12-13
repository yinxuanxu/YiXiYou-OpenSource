namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier9FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(9, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(9, true);
    }
}
