/// <summary>Standard banner tuning (matches Resources/Gacha/StandardSummon defaults).</summary>
sealed class GachaConfig
{
    public float HeroWeight { get; }
    public float SkillWeight { get; }
    public float HeroShardWeight { get; }
    public float SkillShardWeight { get; }
    public int ShardsMin { get; }
    public int ShardsMax { get; }

    public GachaConfig(IConfiguration config)
    {
        var g = config.GetSection("Gacha");
        HeroWeight = g.GetValue("HeroWeight", 1f);
        SkillWeight = g.GetValue("SkillWeight", 4f);
        HeroShardWeight = g.GetValue("HeroShardWeight", 45f);
        SkillShardWeight = g.GetValue("SkillShardWeight", 50f);
        ShardsMin = g.GetValue("ShardsMin", 1);
        ShardsMax = g.GetValue("ShardsMax", 3);
    }
}