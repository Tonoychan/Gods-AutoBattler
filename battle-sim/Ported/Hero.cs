/// <summary>Battle hero data (POCO; Unity uses the Hero MonoBehaviour).</summary>
public sealed class Hero
{
    public HeroStats Stats { get; set; }
    public string DisplayName { get; set; } = "Hero";
    public int MaxHealth { get; set; } = 100;

    public Hero() { Stats = new HeroStats(10, 10, 10, 0, 10, 10); }
    public Hero(string name, HeroStats stats, int maxHealth)
    {
        DisplayName = name;
        Stats = stats;
        MaxHealth = maxHealth;
    }
}