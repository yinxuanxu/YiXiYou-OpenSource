namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier5FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(5, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(5, true);
    }
}
