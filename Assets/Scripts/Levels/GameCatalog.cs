using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// What the player can choose from: playable heroes and equip skills, plus the prefab heroes spawn from.
/// Lives in Resources; refreshed by Tools > Levels > Refresh Game Catalog (also done by the Level Editor).
/// Saved lineups refer to heroes and skills by asset name, looked up here.
/// </summary>
[CreateAssetMenu(fileName = "GameCatalog", menuName = "Heroes/Game Catalog")]
public class GameCatalog : ScriptableObject
{
    public const string ResourcePath = "GameCatalog";

    [Tooltip("Base hero prefab every battle unit is spawned from (then set up from its HeroDefinition).")]
    public GameObject heroPrefab;
    public List<HeroDefinition> heroes = new List<HeroDefinition>();
    public List<SkillDefinition> equipSkills = new List<SkillDefinition>();
    [Tooltip("The Hamsa that scouts on the World Map (a summon, not a playable hero).")]
    public HeroDefinition scout;
    [Tooltip("High Beast art (Assets/Heroes/Beasts): looks for World Map bosses, never playable or summoned.")]
    public List<HeroDefinition> beasts = new List<HeroDefinition>();

    [Tooltip("Heroes switched off for now (HeroDefinition.seasonal): found by name for old reports and replays, never offered.")]
    public List<HeroDefinition> seasonal = new List<HeroDefinition>();
    [Tooltip("Campaign enemies (Assets/Heroes/Enemies): never playable.")]
    public List<HeroDefinition> enemies = new List<HeroDefinition>();

    static GameCatalog instance;
    public static GameCatalog Instance => instance != null ? instance : instance = Resources.Load<GameCatalog>(ResourcePath);

    public HeroDefinition Hero(string assetName) =>
        string.IsNullOrEmpty(assetName) ? null
        : heroes.FirstOrDefault(h => h != null && h.name == assetName) ?? beasts.FirstOrDefault(h => h != null && h.name == assetName)
          ?? enemies.FirstOrDefault(h => h != null && h.name == assetName) ?? seasonal.FirstOrDefault(h => h != null && h.name == assetName)
          ?? (scout != null && scout.name == assetName ? scout : null);

    /// <summary>The hero is switched off for now.</summary>
    public static bool IsSeasonal(string assetName) => Instance != null && Instance.seasonal.Exists(h => h != null && h.name == assetName);

    public SkillDefinition Skill(string assetName) =>
        string.IsNullOrEmpty(assetName) ? null : equipSkills.FirstOrDefault(s => s != null && s.name == assetName);
}
