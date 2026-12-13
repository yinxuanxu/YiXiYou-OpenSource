namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier2FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(2, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(2, true);
    }
}
