namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier7FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(7, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(7, true);
    }
}
