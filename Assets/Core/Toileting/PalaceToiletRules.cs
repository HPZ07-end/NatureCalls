namespace NatureCalls.Core
{
    /// <summary>Approved Palace first-pass parameters. Water simulation and clogging are subsequent stages.</summary>
    public static class PalaceToiletRules
    {
        public const float InitialTankLitres = 6f, ExtraBowlLitres = 4f;
        public const int PaperPerRoll = 12;
        public const float WipeSeconds = .8f;
        public static float PartialFlushLoad(float fullLoad, float actualLitres, float requiredLitres) =>
            requiredLitres <= 0 ? 0 : System.Math.Max(0, fullLoad) * System.Math.Clamp(actualLitres / requiredLitres, 0f, 1f);
    }
}
