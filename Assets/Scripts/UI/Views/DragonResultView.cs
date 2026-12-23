using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>After an attack on the dragon (phase 6 design board): the damage, who did it, the place on the board and the next chest.</summary>
public class DragonResultView : MonoBehaviour
{
    public Image dragon;
    public GameObject bestBadge;
    public TMP_Text damage, damageSub, before, rank, rankNote, chestText;
    public GameObject[] heroes;
    public AvatarIconView[] faces;
    public TMP_Text[] names, amounts;
    public UiProgressBar[] bars;
    public GameObject chestBox;
    public RectTransform chestTiles;
    public RewardTileView tilePrefab;
    public Button watch, done, again;
    public TMP_Text againLabel;
    RewardTiles tiles;

    public void Show(WorldServer.DragonHit h)
    {
        gameObject.SetActive(true);
        var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(h.hero) : null;
        dragon.sprite = HeroMenuArt.Portrait(def);
        dragon.enabled = dragon.sprite != null;
        bestBadge.SetActive(h.best);
        damage.text = h.damage.ToString("N0");
        damageSub.text = $"damage in {h.rounds} round{(h.rounds == 1 ? "" : "s")}";
        before.text = h.before > 0 ? $"{(h.best ? "Before" : "Your best")}: {h.before:N0}" : "Your first attack";
        rank.text = "#" + h.rank;
        int up = h.rankBefore > 0 ? h.rankBefore - h.rank : 0;
        rankNote.text = (up > 0 ? $"Up {up} place{(up == 1 ? "" : "s")}. " : "") + (h.aboveBy > 0 ? $"{h.aboveBy:N0} more to pass {h.aboveName}" : h.rank == 1 ? "Nobody hits harder!" : "");
        bool chest = h.nextTier != null && h.nextTier.points > 0;
        chestBox.SetActive(chest);
        if (chest)
        {
            chestText.text = $"Next chest at {h.nextTier.points:N0}";
            tiles ??= new RewardTiles(chestTiles, tilePrefab, 70f);
            tiles.Show(WorldServer.EventRewardWire.Items(h.nextTier.rewards));
        }
        again.interactable = h.left > 0;
        againLabel.text = h.left > 0 ? $"Attack again: {h.left} left" : "No attacks left";
        foreach (var row in heroes) row.SetActive(false);
    }

    /// <summary>The strongest first.</summary>
    public void ShowTeam(List<string> team, List<int> dealt)
    {
        var list = team.Select((hero, i) => (hero, amount: i < dealt.Count ? dealt[i] : 0)).OrderByDescending(x => x.amount).ToList();
        for (int i = 0; i < heroes.Length; i++)
        {
            heroes[i].SetActive(i < list.Count);
            if (i >= list.Count) continue;
            var def = GameCatalog.Instance != null ? GameCatalog.Instance.Hero(list[i].hero) : null;
            faces[i].Show(def);
            names[i].text = def != null ? def.displayName : list[i].hero;
            amounts[i].text = RewardItem.Short(list[i].amount);
            bars[i].Value = list[i].amount / (float)Mathf.Max(1, list[0].amount);
        }
    }
}
