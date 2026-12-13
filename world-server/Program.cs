// World Map server (step 3 skeleton). Runs on this PC for now (user decision 2026-12-13); hosting is picked at step 5.
// Every request but /health must carry the player's UGS access token: "Authorization: Bearer <token>".
using System.Security.Claims;
using BattleSim;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var ugs = builder.Configuration.GetSection("Ugs");
string projectId = ugs["ProjectId"]!;
var keys = new UgsKeys(ugs["JwksUrl"]!);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;   // keep "sub" as the UGS player id
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = ugs["Issuer"],
            ValidAudience = "upid:" + projectId,   // tokens of this Unity project only
            IssuerSigningKeyResolver = (_, _, kid, _) => keys.Get(kid),
            ClockSkew = TimeSpan.FromMinutes(1),
        };
        o.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = c =>
            {
                c.HttpContext.RequestServices.GetRequiredService<ILogger<UgsKeys>>().LogWarning("Token rejected: {Reason}", c.Exception.Message);
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<GameDatabase>();
builder.Services.AddSingleton<GachaPool>();
builder.Services.AddSingleton(sp => new GachaConfig(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton<GachaService>();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { ok = true, time = DateTime.UtcNow }));

// Who the server thinks you are: the first call the game makes after signing in.
app.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new { playerId = user.FindFirst("sub")?.Value }))
   .RequireAuthorization();

static string? PlayerId(ClaimsPrincipal user) => user.FindFirst("sub")?.Value;

app.MapGet("/wallet", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var w = db.GetWallet(id);
    return w == null ? Results.NotFound() : Results.Ok(WalletJson(w.Value));
}).RequireAuthorization();

app.MapPost("/wallet/bootstrap", (ClaimsPrincipal user, GameDatabase db, WalletBootstrap body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, wallet, error) = db.Bootstrap(id, body.coins, body.gems);
    if (!ok) return Results.Conflict(new { error, wallet = wallet == null ? null : WalletJson(wallet.Value) });
    return Results.Ok(WalletJson(wallet!.Value));
}).RequireAuthorization();

app.MapPost("/wallet/spend", (ClaimsPrincipal user, GameDatabase db, WalletChange body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (body.amount <= 0 || (body.kind != "coins" && body.kind != "gems"))
        return Results.BadRequest(new { error = "invalid_body" });
    var (ok, wallet) = db.Spend(id, body.kind, body.amount);
    return ok
        ? Results.Ok(WalletJson(wallet!.Value))
        : Results.Conflict(new { error = "insufficient", wallet = wallet == null ? null : WalletJson(wallet.Value) });
}).RequireAuthorization();

app.MapPost("/wallet/grant", (ClaimsPrincipal user, GameDatabase db, WalletChange body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (body.amount <= 0 || (body.kind != "coins" && body.kind != "gems"))
        return Results.BadRequest(new { error = "invalid_body" });
    var wallet = db.Grant(id, body.kind, body.amount);
    return wallet == null ? Results.NotFound() : Results.Ok(WalletJson(wallet.Value));
}).RequireAuthorization();

app.MapGet("/heroes", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var h = db.GetHeroes(id);
    return h == null ? Results.NotFound() : Results.Ok(HeroesJson(h.Value));
}).RequireAuthorization();

app.MapPost("/heroes/bootstrap", (ClaimsPrincipal user, GameDatabase db, GameDatabase.HeroesBootstrap body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap, error) = db.BootstrapHeroes(id, body);
    if (!ok) return Results.Conflict(new { error, heroes = snap == null ? null : HeroesJson(snap.Value) });
    return Results.Ok(HeroesJson(snap!.Value));
}).RequireAuthorization();

app.MapPost("/heroes/grant", (ClaimsPrincipal user, GameDatabase db, HeroIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var snap = db.GrantHero(id, body.heroId);
    return snap == null ? Results.NotFound() : Results.Ok(HeroesJson(snap.Value));
}).RequireAuthorization();

app.MapPost("/heroes/grant-shards", (ClaimsPrincipal user, GameDatabase db, HeroShardBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var snap = db.GrantShards(id, body.heroId, body.count);
    return snap == null ? Results.NotFound() : Results.Ok(HeroesJson(snap.Value));
}).RequireAuthorization();

app.MapPost("/heroes/spend-shards", (ClaimsPrincipal user, GameDatabase db, HeroShardBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.SpendShards(id, body.heroId, body.count);
    return ok
        ? Results.Ok(HeroesJson(snap!.Value))
        : Results.Conflict(new { error = "insufficient", heroes = snap == null ? null : HeroesJson(snap.Value) });
}).RequireAuthorization();

app.MapPost("/heroes/combine", (ClaimsPrincipal user, GameDatabase db, HeroIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.CombineHero(id, body.heroId);
    return ok
        ? Results.Ok(HeroesJson(snap!.Value))
        : Results.Conflict(new { error = "cannot_combine", heroes = snap == null ? null : HeroesJson(snap.Value) });
}).RequireAuthorization();

app.MapPost("/heroes/add-xp", (ClaimsPrincipal user, GameDatabase db, HeroXpBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var snap = db.AddXp(id, body.heroId, body.amount);
    return snap == null ? Results.NotFound() : Results.Ok(HeroesJson(snap.Value));
}).RequireAuthorization();

app.MapGet("/skills", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var s = db.GetSkills(id);
    return s == null ? Results.NotFound() : Results.Ok(SkillsJson(s.Value));
}).RequireAuthorization();

app.MapPost("/skills/bootstrap", (ClaimsPrincipal user, GameDatabase db, GameDatabase.SkillsBootstrap body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap, error) = db.BootstrapSkills(id, body);
    if (!ok) return Results.Conflict(new { error, skills = snap == null ? null : SkillsJson(snap.Value) });
    return Results.Ok(SkillsJson(snap!.Value));
}).RequireAuthorization();

app.MapGet("/progress", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var p = db.GetProgress(id);
    return p == null ? Results.NotFound() : Results.Ok(ProgressJson(p.Value));
}).RequireAuthorization();

app.MapPost("/progress/bootstrap", (ClaimsPrincipal user, GameDatabase db, ProgressPushBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var push = ToProgressPush(body);
    var (ok, snap, error) = db.BootstrapProgress(id, push);
    if (!ok) return Results.Conflict(new { error, progress = snap == null ? null : ProgressJson(snap.Value) });
    return Results.Ok(ProgressJson(snap!.Value));
}).RequireAuthorization();

app.MapPost("/progress/push", (ClaimsPrincipal user, GameDatabase db, ProgressPushBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.PushProgress(id, ToProgressPush(body));
    return ok ? Results.Ok(ProgressJson(snap!.Value)) : Results.NotFound();
}).RequireAuthorization();

app.MapPost("/gacha/summon", (ClaimsPrincipal user, GachaService gacha, GachaSummonBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var req = new GachaService.GachaSummonRequest(
        body.pulls, body.coinCost, body.shrineLevel,
        body.forcedHero, body.forcedHeroShards, body.forcedSkillShards);
    var (ok, res, error) = gacha.Summon(id, req);
    if (!ok) return error switch
    {
        "insufficient_coins" => Results.Conflict(new { error }),
        "cost_mismatch" or "invalid_pulls" or "empty_pool" or "summon_disabled" or "not_ready" =>
            Results.BadRequest(new { error }),
        _ => Results.BadRequest(new { error = error ?? "failed" }),
    };
    return Results.Ok(GachaSummonJson(res!));
}).RequireAuthorization();

app.MapPost("/heroes/star-up", (ClaimsPrincipal user, GameDatabase db, HeroIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.StarUp(id, body.heroId);
    return ok
        ? Results.Ok(HeroesJson(snap!.Value))
        : Results.Conflict(new { error = "cannot_star_up", heroes = snap == null ? null : HeroesJson(snap.Value) });
}).RequireAuthorization();

// Step 5.1 stub — real shard state comes in later slices (Docs/BattleSim.md).
app.MapGet("/world/shard", (ClaimsPrincipal user) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(new
    {
        shardId = "dev-1",
        serverTime = DateTime.UtcNow.ToString("O"),
        playerId = id,
        online = false,
        castle = new { honor = 0, defencePoints = 0, x = -1, y = -1 },
    });
}).RequireAuthorization();

// Step 1b.1 — melee-only battle sim (skills not ported yet).
app.MapPost("/battle/simulate", (MeleeSimBody body) =>
{
    var req = new MeleeSimRequest
    {
        Seed = body.seed,
        MaxRounds = body.maxRounds > 0 ? body.maxRounds : 30,
        DecideByHealth = body.decideByHealth,
        Targeting = body.targeting?.ToLowerInvariant() switch
        {
            "random" => SimTargetRule.Random,
            "lowesthealth" => SimTargetRule.LowestHealth,
            _ => SimTargetRule.FrontLine,
        },
        KeepLog = body.keepLog,
        Left = MapUnits(body.left, true),
        Right = MapUnits(body.right, false),
    };
    var res = QuickBattleSim.RunMelee(req.Left, req.Right, req);
    return Results.Ok(new
    {
        outcome = res.Outcome.ToString(),
        res.Seed,
        res.Rounds,
        res.LeftAlive,
        res.RightAlive,
        res.RightHp,
        log = res.Log,
        note = "SimBattleRunner turn loop (1b.4); attach skills on HeroCombatant for full parity",
    });
}).RequireAuthorization();

app.Run();

static List<FightUnit> MapUnits(List<MeleeUnitBody>? list, bool isLeft)
{
    var outList = new List<FightUnit>();
    if (list == null) return outList;
    foreach (var u in list)
    {
        var unit = new FightUnit
        {
            Id = string.IsNullOrEmpty(u.id) ? "?" : u.id,
            IsLeft = isLeft,
            Column = u.column,
            MaxHp = Math.Max(1, u.maxHp > 0 ? u.maxHp : u.hp),
            Hp = Math.Max(1, u.hp > 0 ? u.hp : u.maxHp),
            Shield = Math.Max(0, u.shield),
            Stats = new HeroStats(u.attack, u.defense, u.speed, u.armour, u.intelligence, u.luck),
        };
        if (u.reflectPercent > 0f) unit.Effects.reflectPercent = u.reflectPercent;
        if (u.lifestealPercent > 0f) unit.Effects.lifestealPercent = u.lifestealPercent;
        if (u.counterChancePercent > 0f)
        {
            unit.Effects.counterChancePercent = u.counterChancePercent;
            unit.Effects.counterPower = u.counterPower > 0f ? u.counterPower : 1f;
        }
        if (u.shareDamagePercent > 0f) unit.Effects.shareDamagePercent = u.shareDamagePercent;
        outList.Add(unit);
    }
    return outList;
}

static object WalletJson(GameDatabase.WalletRow w) => new { coins = w.Coins, gems = w.Gems, seeded = w.Seeded };

static object HeroesJson(GameDatabase.HeroesSnapshot h) => new
{
    seeded = h.Seeded,
    owned = h.Owned,
    shards = h.Shards.Select(s => new { id = s.Id, count = s.Count }),
    progress = h.Progress.Select(p => new { hero = p.Hero, level = p.Level, xp = p.Xp, rarity = p.Rarity }),
};

static object SkillsJson(GameDatabase.SkillsSnapshot s) => new
{
    seeded = s.Seeded,
    owned = s.Owned,
    shards = s.Shards.Select(x => new { id = x.Id, count = x.Count }),
};

static object ProgressJson(GameDatabase.ProgressSnapshot p) => new
{
    seeded = p.Seeded,
    highestCleared = p.HighestCleared,
    selectedLevel = p.SelectedLevel,
    stars = p.StarsJson,
    buildings = p.BuildingsJson,
    research = p.ResearchJson,
    quests = p.QuestsJson,
};

static GameDatabase.ProgressPush ToProgressPush(ProgressPushBody b) =>
    new(b.highestCleared, b.selectedLevel, b.stars, b.buildings, b.research, b.quests);

static object GachaSummonJson(GachaService.GachaSummonResponse r) => new
{
    wallet = WalletJson(r.Wallet),
    heroes = HeroesJson(r.Heroes),
    skills = SkillsJson(r.Skills),
    results = r.Results.Select(x => new
    {
        kind = x.Kind,
        heroId = x.HeroId,
        skillId = x.SkillId,
        amount = x.Amount,
        isNew = x.IsNew,
        duplicate = x.Duplicate,
    }),
};

record WalletBootstrap(int coins, int gems);
record WalletChange(string kind, int amount, string? reason);
record HeroIdBody(string heroId);
record HeroShardBody(string heroId, int count);
record HeroXpBody(string heroId, int amount);
record GachaSummonBody(int pulls, int coinCost, int shrineLevel, string? forcedHero, string? forcedHeroShards, string? forcedSkillShards);
record ProgressPushBody(int highestCleared, int selectedLevel, string stars, string buildings, string research, string quests);
record MeleeSimBody(int seed, int maxRounds, bool decideByHealth, string? targeting, bool keepLog, List<MeleeUnitBody>? left, List<MeleeUnitBody>? right);
record MeleeUnitBody(string id, int column, int hp, int maxHp, int shield, int attack, int defense, int speed, int armour, int intelligence, int luck,
    float reflectPercent, float lifestealPercent, float counterChancePercent, float counterPower, float shareDamagePercent);

/// <summary>Unity's public signing keys (JWKS), fetched once and again when a token names a key we haven't seen.</summary>
sealed class UgsKeys(string url)
{
    readonly HttpClient http = new();
    JsonWebKeySet? set;
    DateTime fetched;

    public IEnumerable<SecurityKey> Get(string? kid)
    {
        lock (this)
        {
            bool known = set != null && set.Keys.Any(k => k.Kid == kid);
            if (!known && DateTime.UtcNow - fetched > TimeSpan.FromMinutes(1))   // at most one refetch a minute
            {
                set = new JsonWebKeySet(http.GetStringAsync(url).GetAwaiter().GetResult());
                fetched = DateTime.UtcNow;
            }
            return set?.GetSigningKeys().Where(k => kid == null || k.KeyId == kid) ?? [];
        }
    }
}
