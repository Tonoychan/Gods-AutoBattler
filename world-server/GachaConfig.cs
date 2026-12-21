/// <summary>Standard banner odds: the blueprint's (what the game shows), else appsettings, else the built-in ones.</summary>
sealed class GachaConfig(IConfiguration config)
{
    readonly IConfigurationSection g = config.GetSection("Gacha");
    public float HeroWeight => Blueprint.Number(g.GetValue("HeroWeight", 1f), "gacha", "heroWeight");
    public float SkillWeight => Blueprint.Number(g.GetValue("SkillWeight", 4f), "gacha", "skillWeight");
    public float HeroShardWeight => Blueprint.Number(g.GetValue("HeroShardWeight", 45f), "gacha", "heroShardWeight");
    public float SkillShardWeight => Blueprint.Number(g.GetValue("SkillShardWeight", 50f), "gacha", "skillShardWeight");
    public int ShardsMin => (int)Blueprint.Number(g.GetValue("ShardsMin", 1), "gacha", "shardsMin");
    public int ShardsMax => Math.Max(ShardsMin, (int)Blueprint.Number(g.GetValue("ShardsMax", 3), "gacha", "shardsMax"));
}
