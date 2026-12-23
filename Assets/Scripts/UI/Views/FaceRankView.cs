using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A hero's level and stars over its face (Lineup cells and roster cards): only the earned stars show.</summary>
public class FaceRankView : MonoBehaviour
{
    public TMP_Text level;
    public Image[] stars;

    public void Show(HeroDefinition hero)
    {
        gameObject.SetActive(hero != null);
        if (hero == null) return;
        var prog = PlayerHeroes.Current.Hero(hero.name);
        level.text = $"Lv.{prog.level}";
        for (int i = 0; i < stars.Length; i++) stars[i].gameObject.SetActive(i <= (int)prog.rarity);
    }
}
