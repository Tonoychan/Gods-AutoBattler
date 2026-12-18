using System;
using UnityEngine;

/// <summary>While the castle burns on the World Map, every building in the Town burns too, under a banner to put it out.</summary>
public partial class TownController
{
    float nextBurnTick;

    void TickBurning(bool covered)
    {
        if (Time.unscaledTime < nextBurnTick || !TownFeatures.IsUnlocked(TownFeatures.WorldMap)) return;
        nextBurnTick = Time.unscaledTime + 0.5f;
        var w = World.Service;
        w.Burn();
        if (covered) return;
        long left = w.Player.BurnLeft(DateTime.UtcNow.Ticks);
        hud.SetBurning(TimeSpan.FromTicks(left).TotalSeconds, w.DouseCost(), PutOut);
        foreach (var t in nameTags)
        {
            var art = t.building.GetComponent<SpriteRenderer>();
            if (left > 0 && t.fire == null)
            {
                // sized by the painted outline (the picture has empty borders)
                var b = t.building.GetComponent<Collider2D>().bounds;
                t.fire = MapFx.Fire(art, b.size.x, art.bounds.center.y - b.min.y - b.size.x * 0.18f);
            }
            if (t.fire == null) continue;
            t.fire.SetActive(left > 0);
            art.color = left > 0 ? MapFx.Scorched : Color.white;
        }
    }

    void PutOut()
    {
        Toast(World.Service.Douse() ?? "The fire is out");
        nextBurnTick = 0f;
    }
}
