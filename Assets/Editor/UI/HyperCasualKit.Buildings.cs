using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Build entry points for the buildings and two small helpers Alliance uses; the parchment building
/// popups are in HyperCasualKit.BuildingPopups.cs, Research in HyperCasualKit.ResearchScreen.cs.</summary>
public static partial class HyperCasualKit
{
    static void BuildBuildings(UiScreens reg, bool overwrite)
    {
        reg.benefitRow = SavePrefab<BenefitRowView>(MakeBenefitRow(), ItemDir, "BenefitRow", overwrite);
        reg.buildingMenu = SavePrefab<BuildingMenuView>(MakeBuildingMenu(), ScreenDir, "BuildingMenu", overwrite);
        reg.buildingPanel = SavePrefab<BuildingPanelView>(MakeBuildingPanel(), ScreenDir, "BuildingPanel", overwrite);
    }

    static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = NewUI(name, parent);
        var rt = (RectTransform)go.transform;
        Pin(rt, anchor, pos, size);
        return rt;
    }

    static Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float size, Color color)
    {
        var go = NewUI(name, parent);
        Pin((RectTransform)go.transform, anchor, pos, new Vector2(size, size));
        var img = AddImage(go, sprite, false);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }
}

/// <summary>Town Hall, Coin Mine and Academy research screens.</summary>
public static partial class HyperCasualKit
{
    static void BuildBuildingScreens(UiScreens reg, bool overwrite)
    {
        reg.featureRow = SavePrefab<FeatureRowView>(MakeFeatureRow(), ItemDir, "FeatureRow", overwrite);
        reg.townHall = SavePrefab<TownHallView>(MakeTownHall(), ScreenDir, "TownHall", overwrite);
        reg.coinMine = SavePrefab<CoinMineView>(MakeCoinMine(), ScreenDir, "CoinMine", overwrite);
        reg.researchNode = SavePrefab<ResearchNodeView>(MakeResearchNode(), ItemDir, "ResearchNode", overwrite);
        reg.research = SavePrefab<ResearchView>(MakeResearch(), ScreenDir, "Research", overwrite);
    }
}
