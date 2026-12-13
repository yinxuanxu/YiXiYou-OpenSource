namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier8FullScale
    {
        public static void Run() => BuildNineHeavenTierRoute.Build(8, false);
        public static void RunDressed() => BuildNineHeavenTierRoute.Build(8, true);
    }
}
