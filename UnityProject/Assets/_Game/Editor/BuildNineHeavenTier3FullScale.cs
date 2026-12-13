namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier3FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(3, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(3, true);
    }
}
