namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier4FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(4, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(4, true);
    }
}
