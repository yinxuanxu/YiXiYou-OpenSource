namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier6FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(6, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(6, true);
    }
}
