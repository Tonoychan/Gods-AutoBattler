using System;

/// <summary>JSON shape of server/blueprint.json (JsonUtility).</summary>
[Serializable]
public class ServerBlueprintFile
{
    public int schemaVersion;
    public int version;
    public ServerFeatureFlags featureFlags;
    public ServerHeroEntry[] heroes;
    public ServerSkillEntry[] skills;
    public ServerQuestCatalogEntry[] questCatalog;
    public string[] dailyQuestIds;
    public string[] weeklyQuestIds;
    public ServerQuestChestEntry[] dailyChests;
    public ServerQuestChestEntry[] weeklyChests;
    public ServerRewardCatalogEntry[] rewardCatalog;
    public ServerSignInConfig signIn;
}

[Serializable]
public class ServerSignInConfig
{
    public int makeUpCost;
    public int ownedHeroShards;
    public string monthHeroStartId;
    public int monthHeroAnchorYear;
    public int monthHeroAnchorMonth;
    public string[] dayRewardIds;
}

[Serializable]
public class ServerFeatureFlags
{
    public bool maintenanceMode;
    public bool allowSummon;
    public bool allowShop;
}

[Serializable]
public class ServerHeroEntry
{
    public string id;
    public bool live;
    public bool inSummonPool;
    public bool inDeals;
    public bool showInRoster;
    public string displayNameOverride;
    public string descriptionOverride;
    public string signatureSkillId;
    public int maxHealthOverride;
}

[Serializable]
public class ServerSkillEntry
{
    public string id;
    public bool live;
    public bool inSummonPool;
    public bool inDeals;
    public bool showInSkills;
    public string displayNameOverride;
    public string descriptionOverride;
}

[Serializable]
public class ServerQuestCatalogEntry
{
    public string id;
    public string name;
    public string kind;
    public int goal;
    public int points;
    public string iconImage;
    public string go;
    public string colorHex;
}

[Serializable]
public class ServerQuestChestEntry
{
    public int pointsRequired;
    public string chestSprite;
    public string[] rewardIds;
}

[Serializable]
public class ServerRewardCatalogEntry
{
    public string id;
    public string type;
    public int amount;
    public string heroId;
    public string skillId;
}