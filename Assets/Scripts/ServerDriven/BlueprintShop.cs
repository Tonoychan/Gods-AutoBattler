using System;
using System.Collections.Generic;

/// <summary>Server-driven Shop / Deals IAP metadata (SKUs). Gameplay payouts still use client tables until wired.</summary>
public static class BlueprintShop
{
    static ServerShopConfig cfg;

    public static void SetConfig(ServerShopConfig entry) => cfg = entry;

    public static bool TryBundleSku(string bundleId, out string skuId)
    {
        skuId = null;
        if (cfg?.bundles == null || string.IsNullOrEmpty(bundleId)) return false;
        foreach (var b in cfg.bundles)
        {
            if (b != null && b.id == bundleId && b.live && !string.IsNullOrEmpty(b.skuId))
            {
                skuId = b.skuId;
                return true;
            }
        }
        return false;
    }

    public static string HeroPackSku(string heroId)
    {
        if (cfg?.heroPacks == null || string.IsNullOrEmpty(heroId)) return null;
        var baseSku = string.IsNullOrEmpty(cfg.heroPacks.defaultSkuId) ? "com.gods.deals.pack.hero" : cfg.heroPacks.defaultSkuId.TrimEnd('.');
        var slug = Slug(heroId);
        return $"{baseSku}.{slug}";
    }

    public static string SkillPackSku(string skillId)
    {
        if (cfg?.skillPacks == null || string.IsNullOrEmpty(skillId)) return null;
        var baseSku = string.IsNullOrEmpty(cfg.skillPacks.defaultSkuId) ? "com.gods.deals.pack.skill" : cfg.skillPacks.defaultSkuId.TrimEnd('.');
        var slug = Slug(skillId);
        return $"{baseSku}.{slug}";
    }

    static string Slug(string id)
    {
        if (string.IsNullOrEmpty(id)) return "unknown";
        var chars = new List<char>();
        bool prevUnderscore = false;
        foreach (var c in id)
        {
            if (char.IsLetterOrDigit(c))
            {
                chars.Add(char.ToLowerInvariant(c));
                prevUnderscore = false;
            }
            else if (!prevUnderscore)
            {
                chars.Add('_');
                prevUnderscore = true;
            }
        }
        while (chars.Count > 0 && chars[0] == '_') chars.RemoveAt(0);
        while (chars.Count > 0 && chars[^1] == '_') chars.RemoveAt(chars.Count - 1);
        return chars.Count > 0 ? new string(chars.ToArray()) : "unknown";
    }
}