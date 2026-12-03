using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Every level in play order (chapter, then number). Lives in Resources so the game can find it;
/// the Level Editor keeps it up to date (Tools > Levels > Level Editor).
/// </summary>
[CreateAssetMenu(fileName = "LevelDatabase", menuName = "Heroes/Level Database")]
public class LevelDatabase : ScriptableObject
{
    public const string ResourcePath = "LevelDatabase";
    public List<LevelDefinition> levels = new List<LevelDefinition>();

    static LevelDatabase instance;
    public static LevelDatabase Instance => instance != null ? instance : instance = Resources.Load<LevelDatabase>(ResourcePath);

    public int Count => levels.Count;
    public LevelDefinition Get(int index) => index >= 0 && index < levels.Count ? levels[index] : null;
    public int IndexOf(LevelDefinition level) => levels.IndexOf(level);
    public int IndexOf(string id) => levels.FindIndex(l => l != null && l.Id == id);

    public void Sort()
    {
        levels = levels.Where(l => l != null).Distinct().OrderBy(l => l.chapter).ThenBy(l => l.number).ToList();
    }
}
