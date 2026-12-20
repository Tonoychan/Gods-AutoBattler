/// <summary>Beast / coin point tuning — match Unity WorldRules.</summary>
static class WorldPveRules
{
    public const int BeastRespawnMinutes = 10;
    public const int CoinPointRespawnMinutes = 5;
    public const int BeastCoinsPerLevel = 200;
    public const int CoinPointCoinsPerLevel = 500;
    /// <summary>Food / Wood / Stone points (coin points whose Look is the resource): a win pays level x this.</summary>
    public static int ResourcePerLevel(string kind) => kind == "stone" ? 1200 : 1500;
    public static bool IsResource(string? look) => look is "food" or "wood" or "stone";
    public static string ResourceName(string kind) => kind == "food" ? "Food" : kind == "wood" ? "Wood" : "Stone";
    public const int BeastXpPerLevel = 40;
    public const float LossXp = 0.25f;
    public const float BeastGemChance = 0.2f;
    public const int DownMinutes = 15;
}