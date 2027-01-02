// World Map server (step 3 skeleton). Runs on this PC for now (user decision 2026-12-13); hosting is picked at step 5.
// Every request but /health must carry the player's UGS access token: "Authorization: Bearer <token>".
using System.Security.Claims;
using BattleSim;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

if (args.Contains("migrate-sqlite-to-postgres", StringComparer.OrdinalIgnoreCase))
{
    SqliteToPostgresMigrator.Run(builder.Configuration);
    return;
}
if (args.Contains("selfcheck-map", StringComparer.OrdinalIgnoreCase))
{
    bool ok = WorldMapService.SelfCheck();
    Console.WriteLine(ok ? "map self-check OK" : "map self-check FAILED");
    Environment.ExitCode = ok ? 0 : 1;
    return;
}
var ugs = builder.Configuration.GetSection("Ugs");
string projectId = ugs["ProjectId"]!;
var keys = new UgsKeys(ugs["JwksUrl"]!);
// the UGS environment whose players this server takes (the token's "envName:" audience); empty: any of the project's
string ugsEnv = ugs["Environment"] ?? "";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;   // keep "sub" as the UGS player id
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = ugs["Issuer"],
            // tokens of this Unity project only, and of this server's environment (a dev build can't reach the live server)
            AudienceValidator = (auds, _, _) => auds.Contains("upid:" + projectId) && (ugsEnv.Length == 0 || auds.Contains("envName:" + ugsEnv)),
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
builder.Services.AddSingleton<HeroCombatData>();
builder.Services.AddSingleton<WorldCastleFightService>();
builder.Services.AddSingleton<WorldPveFightService>();
builder.Services.AddSingleton<WorldBuildingFightService>();
builder.Services.AddSingleton<WorldRallyFightService>();
builder.Services.AddSingleton<WorldChatService>();
builder.Services.AddSingleton<WorldPrivateChatService>();
builder.Services.AddSingleton<IdleChest>();
builder.Services.AddSingleton<WorldMapService>();
builder.Services.AddSingleton<EventBoards>();
builder.Services.AddSingleton<PowerSurge>();
builder.Services.AddSingleton<TokenShop>();
builder.Services.AddSingleton<NewPlayer>();
builder.Services.AddSingleton<MainQuest>();
builder.Services.AddSingleton<MythQuiz>();
builder.Services.AddSingleton<LiftGovardhan>();
builder.Services.AddSingleton<BossRush>();
builder.Services.AddSingleton<Tandava>();
builder.Services.AddSingleton<TrimurtiTower>();
builder.Services.AddSingleton<DivinePath>();
builder.Services.AddSingleton<BattleHonors>();
builder.Services.AddSingleton<AsuraInvasion>();
builder.Services.AddSingleton<BarbarianSiege>();
builder.Services.AddSingleton<KingdomKnockout>();
builder.Services.AddSingleton<KingdomWar>();
builder.Services.AddSingleton<DragonFeast>();
builder.Services.AddSingleton<InvasionFightService>();
builder.Services.AddSingleton<TreasureHunt>();
builder.Services.AddSingleton<Caravans>();
builder.Services.AddSingleton<AllianceDuel>();
builder.Services.AddSingleton<MokshaPatam>();
builder.Services.AddSingleton<KuberasWheel>();
builder.Services.AddSingleton<MirrorBrawl>();
builder.Services.AddSingleton<KurukshetraDraft>();
builder.Services.AddSingleton<RelicLabyrinth>();
builder.Services.AddSingleton<SamudraManthan>();
builder.Services.AddSingleton<SummonFestival>();
builder.Services.AddSingleton<EventCheats>();
builder.Services.AddSingleton<WorldShopService>();
builder.Services.AddSingleton<WorldMarchService>();
builder.Services.AddSingleton<WorldScoutService>();
builder.Services.AddSingleton<WorldAllianceService>();
builder.Services.AddSingleton<CampaignFights>();
builder.Services.AddSingleton<QuestRewards>();
builder.Services.AddSingleton<StoreService>();
builder.Services.AddSingleton<ArenaService>();
builder.Services.AddSingleton<PvpService>();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // hosted, Caddy is another container: trust it (the server's own port is never public there, deploy/docker-compose.yml)
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();
Blueprint.Use(app.Configuration, app.Logger);   // the live game data, the same version the game loads
app.UseForwardedHeaders();
EventSchedule.War = app.Services.GetRequiredService<KingdomWar>().Change;
WorldAllianceService.BotAlliances = app.Environment.IsDevelopment();   // the map's bot alliances are joinable on Dev only
// testers' server (NoBots): no bot castles on the map, no bots on the Arena and PvP ladders (Dev keeps them all)
bool noBots = app.Configuration.GetValue("NoBots", false);
WorldMapService.NoBots = ArenaService.NoBots = PvpService.NoBots = noBots;
SamudraManthan.Bots = app.Configuration.GetValue("ManthanBots", app.Environment.IsDevelopment());
WorldRallyRules.Bots = app.Configuration.GetValue("RallyBots", app.Environment.IsDevelopment());   // the setting is for tests
Caravans.Bots = app.Configuration.GetValue("CaravanBots", app.Environment.IsDevelopment());
// request tracing only when asked for (--DevHttpTrace=true): on in all of Development it flooded the log and slowed replies
if (app.Configuration.GetValue("DevHttpTrace", false))
    app.UseMiddleware<DevHttpTraceMiddleware>();
// Local multi-player tests only (tools/server-tests): in Development with DevAuth=true, "X-Dev-Player: <name>" signs the
// request in as player "dev-<name>" without a UGS token. Never on in Production.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue("DevAuth", false))
    app.Use((ctx, next) =>
    {
        string? who = ctx.Request.Headers["X-Dev-Player"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(who))
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "dev-" + who) }, "Dev"));
        return next(ctx);
    });
app.UseAuthentication();
app.UseAuthorization();
// analytics: every currency change is tagged with the request that made it (Analytics.cs, the admin Analytics page)
app.Use((ctx, next) => { Analytics.Source.Value = ctx.Request.Path.Value; return next(ctx); });
// testers: every event on all week, none locked behind the Town Hall (deploy/docker-compose.yml AllEventsOpen)
EventSchedule.AllOpen = app.Configuration.GetValue("AllEventsOpen", false);
EventLevels.On = app.Configuration.GetValue("EventLevels", true) && !EventSchedule.AllOpen;   // the setting is for tests
GameDatabase.KingdomSize = app.Configuration.GetValue("KingdomSize", GameDatabase.KingdomSize);
app.Use((ctx, next) =>
{
    // everything this request does is in its player's kingdom
    if (PlayerId(ctx.User) is not { } id) return next(ctx);
    var db = ctx.RequestServices.GetRequiredService<GameDatabase>();
    db.MarkSeen(id, DateTime.UtcNow);   // retention: the days each player used the game
    Kingdom.Enter(db.KingdomOf(id));
    // the map asks for its hunt every few seconds: none is an answer, not an error
    if (EventLevels.Refused(db, id, ctx.Request.Path) is { } why)
        return ctx.Request.Path == "/events/treasureHunt" ? ctx.Response.WriteAsJsonAsync(new { state = (object?)null }) : Results.BadRequest(new { error = why }).ExecuteAsync(ctx);
    return next(ctx);
});

// Docs/ServerRewards.md step 6: every reward comes from a server claim now; the grant routes are for the debug menu, so
// only Development answers them (Rewards:Grants to say otherwise). 400: the game drops its queued change, takes the server's.
bool grantsOn = app.Configuration.GetValue("Rewards:Grants", app.Environment.IsDevelopment());
string[] grantRoutes = ["/wallet/grant", "/heroes/grant", "/heroes/grant-shards", "/heroes/add-xp", "/skills/grant", "/skills/grant-shards"];
app.Use((ctx, next) => !grantsOn && HttpMethods.IsPost(ctx.Request.Method) && grantRoutes.Contains(ctx.Request.Path.Value)
    ? Results.BadRequest(new { error = "grants_off" }).ExecuteAsync(ctx) : next(ctx));

// The admin tool's Players page (server/): read only, answered only with the shared AdminKey (deploy/.env), never a player token.
string adminKey = app.Configuration["AdminKey"] ?? "";
bool AdminOk(HttpRequest req) => adminKey.Length >= 24 && req.Headers["X-Admin-Key"].ToString() is { Length: > 0 } k
    && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(k), System.Text.Encoding.UTF8.GetBytes(adminKey));
string ProfileName(GameDatabase db, string id)   // the name the player chose (profile), else their castle's
{
    try { if (System.Text.Json.Nodes.JsonNode.Parse(db.GetProgress(id)?.ProfileJson ?? "{}")?["name"]?.GetValue<string>() is { Length: > 0 } n) return n; }
    catch (Exception) { }
    return db.GetPlayerCastle(id)?.Name ?? "";
}
app.MapGet("/admin/players", (HttpRequest req, GameDatabase db) =>
{
    if (!AdminOk(req)) return Results.Unauthorized();
    var rows = db.ListPlayers().Select(p =>
    {
        var w = db.GetWallet(p.Id);
        var castle = db.GetPlayerCastle(p.Id);
        return new
        {
            id = p.Id, name = ProfileName(db, p.Id), updated = p.UpdatedUtc,
            coins = w?.Coins ?? 0, gems = w?.Gems ?? 0, food = w?.Food ?? 0, wood = w?.Wood ?? 0, stone = w?.Stone ?? 0,
            heroes = db.GetHeroes(p.Id)?.Owned.Count ?? 0, campaign = db.GetProgress(p.Id)?.HighestCleared ?? -1,
            townHall = Town.BuildingLevel(db, p.Id, Town.TownHall), power = castle?.Power ?? 0, alliance = db.AllianceTagOf(p.Id),
        };
    }).ToList();
    return Results.Ok(new { count = rows.Count, players = rows });
});
// the admin Analytics page (Docs/Analytics.md): events by kind, and every currency's sources and sinks by request
app.MapGet("/admin/analytics", (HttpRequest req, GameDatabase db, int? days) =>
{
    if (!AdminOk(req)) return Results.Unauthorized();
    var since = DateTime.UtcNow.AddDays(-Math.Clamp(days ?? 7, 1, 90));
    return Results.Ok(new { events = db.EventCounts(since).Select(e => new { e.kind, e.count, e.players }), economy = db.Economy(since) });
});

app.MapGet("/admin/retention", (HttpRequest req, GameDatabase db, int? days) =>
{
    if (!AdminOk(req)) return Results.Unauthorized();
    var now = DateTime.UtcNow;
    int n = Math.Clamp(days ?? 30, 1, 120);
    return Results.Ok(new
    {
        days = db.Retention(now, n),
        events7d = db.EventCounts(now.AddDays(-7)).Select(e => new { e.kind, e.count, e.players }),
    });
});
app.MapGet("/admin/players/{id}", (HttpRequest req, GameDatabase db, string id) =>
{
    if (!AdminOk(req)) return Results.Unauthorized();
    if (db.GetWallet(id) is not { } w) return Results.NotFound(new { error = "No such player" });
    var castle = db.GetPlayerCastle(id);
    var run = db.NewPlayerRun(id);
    return Results.Ok(new
    {
        id, name = ProfileName(db, id),
        wallet = WalletJson(w),
        heroes = db.GetHeroes(id) is { } h ? HeroesJson(h) : null,
        skills = db.GetSkills(id) is { } s ? SkillsJson(s) : null,
        progress = db.GetProgress(id) is { } p ? ProgressJson(p) : null,
        castle = castle == null ? null : new { castle.Name, castle.Avatar, castle.Tag, castle.Power, castle.X, castle.Y, castle.Honor },
        alliance = db.AllianceTagOf(id),
        newPlayerStarted = run?.start,
        claims = db.ClaimsOf(id).Select(c => new { source = c.Source, key = c.Key, utc = c.Utc }),
    });
});

app.MapGet("/health", (GameDatabase db) =>
    Results.Ok(new { ok = true, time = DateTime.UtcNow, database = db.ProviderName }));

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

// A new account's first sync ("bootstrap") seeds the server from the device. Hosted, the device's numbers are ignored
// and the account starts as a new player (FreshAccounts, default on outside Development): a restored Android backup
// or an edited save can't put anything on the server. Development keeps the copy, for testing with a local save.
bool freshAccounts = app.Configuration.GetValue("FreshAccounts", !app.Environment.IsDevelopment());

app.MapPost("/wallet/bootstrap", (ClaimsPrincipal user, GameDatabase db, WalletBootstrap body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (freshAccounts) body = new WalletBootstrap(0, 0, 0, 0, 0);
    var (ok, wallet, error) = db.Bootstrap(id, body.coins, body.gems, body.food, body.wood, body.stone);
    if (!ok) return Results.Conflict(new { error, wallet = wallet == null ? null : WalletJson(wallet.Value) });
    return Results.Ok(WalletJson(wallet!.Value));
}).RequireAuthorization();

app.MapPost("/wallet/spend", (ClaimsPrincipal user, GameDatabase db, WalletChange body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (body.amount <= 0 || !WalletRules.Kinds.Contains(body.kind))
        return Results.BadRequest(new { error = "invalid_body" });
    var (ok, wallet) = db.Spend(id, body.kind, body.amount);
    if (ok && body.kind == "coins" && body.reason is not ("raided" or "burned")) Activity.Report(db, id, Activity.CoinsSpent, body.amount);
    if (ok && body.kind == "gems") db.LogEvent(id, "gems_spent", $"{body.amount}:{body.reason}");
    return ok
        ? Results.Ok(WalletJson(wallet!.Value))
        : Results.Conflict(new { error = "insufficient", wallet = wallet == null ? null : WalletJson(wallet.Value) });
}).RequireAuthorization();

app.MapPost("/wallet/grant", (ClaimsPrincipal user, GameDatabase db, WalletChange body, ILogger<GameDatabase> log) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (body.amount <= 0 || !WalletRules.Kinds.Contains(body.kind))
        return Results.BadRequest(new { error = "invalid_body" });
    // shortcut: the device decides this reward (Docs/ServerRewards.md); until each source moves to the server, every grant is logged
    if ((body.reason ?? "").StartsWith("mock_purchase", StringComparison.Ordinal) && !GameRules.MockPurchases)
        return Results.BadRequest(new { error = "purchases_off" });
    log.LogInformation("Grant {Player} +{Amount} {Kind} ({Reason})", id, body.amount, body.kind, body.reason);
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
    if (freshAccounts) body = new GameDatabase.HeroesBootstrap();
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

app.MapPost("/skills/combine", (ClaimsPrincipal user, GameDatabase db, SkillIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.CombineSkill(id, body.skillId);
    return ok
        ? Results.Ok(SkillsJson(snap!.Value))
        : Results.Conflict(new { error = "cannot_combine", skills = snap == null ? null : SkillsJson(snap.Value) });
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
    if (freshAccounts) body = new GameDatabase.SkillsBootstrap();
    var (ok, snap, error) = db.BootstrapSkills(id, body);
    if (!ok) return Results.Conflict(new { error, skills = snap == null ? null : SkillsJson(snap.Value) });
    return Results.Ok(SkillsJson(snap!.Value));
}).RequireAuthorization();

app.MapPost("/skills/grant", (ClaimsPrincipal user, GameDatabase db, SkillIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var s = db.GrantSkill(id, body.skillId);
    return s == null ? Results.Conflict(new { error = "not_ready" }) : Results.Ok(SkillsJson(s.Value));
}).RequireAuthorization();

app.MapPost("/skills/grant-shards", (ClaimsPrincipal user, GameDatabase db, SkillShardBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var s = db.GrantSkillShards(id, body.skillId, body.count);
    return s == null ? Results.Conflict(new { error = "not_ready" }) : Results.Ok(SkillsJson(s.Value));
}).RequireAuthorization();

app.MapPost("/skills/spend-shards", (ClaimsPrincipal user, GameDatabase db, SkillShardBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var s = db.SpendSkillShards(id, body.skillId, body.count);
    return s == null ? Results.Conflict(new { error = "not_enough_shards", skills = db.GetSkills(id) is { } n ? SkillsJson(n) : null })
                     : Results.Ok(SkillsJson(s.Value));
}).RequireAuthorization();

app.MapPost("/skills/upgrade", (ClaimsPrincipal user, GameDatabase db, SkillIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var before = db.GetWallet(id);
    var (ok, snap, wallet, error) = db.UpgradeSkill(id, body.skillId);
    if (ok)
    {
        Activity.Report(db, id, Activity.SkillUpgrade);
        Activity.Report(db, id, Activity.CoinsSpent, (before?.Coins ?? 0) - (wallet?.Coins ?? 0));
    }
    object? Skills() => snap == null ? null : SkillsJson(snap.Value);
    object? Wallet() => wallet == null ? null : new { coins = wallet.Value.Coins, gems = wallet.Value.Gems };
    return ok ? Results.Ok(new { skills = Skills(), wallet = Wallet() })
              : Results.Conflict(new { error, skills = Skills(), wallet = Wallet() });
}).RequireAuthorization();

app.MapPost("/skills/bootstrap-levels", (ClaimsPrincipal user, GameDatabase db, SkillLevelsBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var s = db.BootstrapSkillLevels(id, freshAccounts ? [] : body.levels ?? []);
    return s == null ? Results.Conflict(new { error = "not_ready" }) : Results.Ok(SkillsJson(s.Value));
}).RequireAuthorization();

app.MapGet("/progress", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    Town.Refresh(db, id);   // builds and research that are due finish first
    var p = db.GetProgress(id);
    return p == null ? Results.NotFound() : Results.Ok(ProgressJson(p.Value));
}).RequireAuthorization();

app.MapPost("/progress/bootstrap", (ClaimsPrincipal user, GameDatabase db, ProgressPushBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var push = ToProgressPush(body);
    // fresh: no campaign or quests from the device; the profile keeps the name and looks but the tutorials start again
    if (freshAccounts) push = push with { HighestCleared = -1, SelectedLevel = 0, StarsJson = null, QuestsJson = null, ProfileJson = FreshProfile(push.ProfileJson) };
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

// ---------------------------------------------------------------- Town: the server owns buildings and research (Docs/ServerAuthority.md, phase 1)
app.MapPost("/town/upgrade", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.Upgrade(db, id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/town/rebuild", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.Rebuild(db, id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/town/speedup", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.SpeedUp(db, id, body.kind ?? "", body.id))).RequireAuthorization();
app.MapPost("/town/bless", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.Bless(db, id, body.kind ?? ""))).RequireAuthorization();
app.MapPost("/town/collect", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (error, amount, kind) = Town.Collect(db, id, body.id ?? "");
    if (error == "not_ready") return Results.Conflict(new { error });
    if (error == null && amount > 0) Activity.Report(db, id, Activity.Collect);   // counted here, never on the device's word
    var p = db.GetProgress(id);
    var w = db.GetWallet(id);
    return Results.Ok(new { error, amount, kind, progress = p == null ? null : ProgressJson(p.Value), wallet = w == null ? null : WalletJson(w.Value) });
}).RequireAuthorization();
// trades the server does itself (Docs/ServerRewards.md): Kubera's Market and the coin top-up with gems
app.MapPost("/town/market-trade", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TradeReply(PlayerId(user), db, id => Town.MarketTrade(db, id, body.id ?? "", body.kind ?? "", body.amount, body.tzMinutes))).RequireAuthorization();
app.MapPost("/town/market-buy", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TradeReply(PlayerId(user), db, id => Town.MarketBuy(db, id, body.kind ?? "", body.amount))).RequireAuthorization();
app.MapPost("/town/gems-to-coins", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TradeReply(PlayerId(user), db, id => Town.GemsToCoins(db, id, body.amount))).RequireAuthorization();
// the Gurukul and Tirtha Hall: the server's timers and payouts (Docs/ServerRewards.md)
app.MapPost("/town/gurukul-start", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Counted(db, id, Activity.TrainHours, body.hours, Town.GurukulStart(db, id, body.amount, body.id ?? "", body.hours)))).RequireAuthorization();
app.MapPost("/town/gurukul-claim", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.GurukulClaim(db, id, body.amount))).RequireAuthorization();
app.MapPost("/town/tirtha-list", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.TirthaList(db, id, body.tzMinutes))).RequireAuthorization();
app.MapPost("/town/tirtha-send", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Counted(db, id, Activity.Pilgrimage, 1, Town.TirthaSend(db, id, body.amount, body.heroes ?? [], body.tzMinutes)))).RequireAuthorization();
app.MapPost("/town/tirtha-claim", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.TirthaClaim(db, id, body.amount))).RequireAuthorization();
app.MapPost("/town/add-builder", (ClaimsPrincipal user, GameDatabase db) =>   // older games; new ones buy it at /store/buy
    TownReply(PlayerId(user), db, id => GameRules.MockPurchases ? Town.AddBuilder(db, id) : "purchases_off")).RequireAuthorization();
app.MapPost("/research/start", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    TownReply(PlayerId(user), db, id => Town.StartResearch(db, id, body.id ?? ""))).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/town", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
        TownReply(PlayerId(user), db, id => Town.Debug(db, id, body.action ?? ""))).RequireAuthorization();
if (app.Environment.IsDevelopment())   // the cheat menu's hero and collection buttons: the server's data, so they stick
    app.MapPost("/debug/heroes", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        switch (body.action)
        {
            case "max": db.DebugMaxHeroes(id, HeroProgression.TopRarity, HeroProgression.LevelCap(HeroProgression.TopRarity), 11); break;   // 11: Unity Progression.MaxSkillLevel
            case "reset-collection": db.DebugResetCollection(id); break;
            case "reset-progress": db.DebugResetProgress(id); break;
            default: return Results.BadRequest(new { error = "Unknown action" });
        }
        return Results.Ok(new { ok = true });
    }).RequireAuthorization();

// events (Docs/Events.md): the ones running now and in the next 7 days
// a held event letter (EventBoards.MailHeld): the player taps Claim, its prize goes into the account
app.MapPost("/events/mail/claim", (ClaimsPrincipal user, EventBoards boards, EventMailClaimBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : boards.ClaimMail(id, body.id ?? "") is { } given ? Results.Ok(new { given }) : Results.BadRequest(new { error = "already_claimed" })).RequireAuthorization();

app.MapGet("/events/active", (ClaimsPrincipal user, ILoggerFactory logs, EventBoards boards, PowerSurge surge, TokenShop tokens, NewPlayer first, MythQuiz quiz, LiftGovardhan hill, BossRush rush, Tandava trial, TrimurtiTower tower, DivinePath pass, BattleHonors honors, AsuraInvasion invasion, TreasureHunt hunt, AllianceDuel duel, MokshaPatam moksha, KuberasWheel wheel, MirrorBrawl brawl, KurukshetraDraft draft, RelicLabyrinth labyrinth, SamudraManthan manthan, SummonFestival festival, BarbarianSiege siege, DragonFeast dragon, KingdomKnockout knockout, KingdomWar war, GameDatabase db) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var now = EventClock.Now;
    Town.Refresh(db, id);   // a Town Hall that is due by now opens its events
    knockout.Upkeep(now);
    siege.Upkeep(now);   // its last waves count for the boards that are paid now
    war.PayDue(id, now);
    boards.Settle(now);
    hill.PayDue(id, now);
    moksha.PayDue(id, now);
    draft.PayDue(id, now);
    labyrinth.PayDue(id, now);
    manthan.PayDue(id, now);
    first.Close(id, now);
    int have = tokens.Tokens(id, now);   // last week's become coins: before the letters are taken
    return Results.Ok(new
    {
        serverTime = now.ToString("O"), daysAhead = EventClock.DaysAhead,
        events = First().Concat(EventSchedule.Runs(now, logs.CreateLogger("Events")).Select(r =>
        {
            bool on = r.ActiveAt(now);
            var card = !on || !EventLevels.Open(db, id, r.Type) ? ("", 0L, 0L, 0) : r.Type switch
            {
                PowerSurge.Type => surge.Card(id, r, now), MythQuiz.Type => quiz.Card(id, now), LiftGovardhan.Type => hill.Card(r, now),
                BossRush.Type => rush.Card(id, r, now), Tandava.Type => trial.Card(id, r, now), DivinePath.Type => pass.Card(id, r, now),
                BattleHonors.Type => honors.Card(id, r, now), AsuraInvasion.Type => invasion.Card(id, r, now), BarbarianSiege.Type => siege.Card(id, r, now), DragonFeast.Type => dragon.Card(id, r, now), KingdomKnockout.Type => knockout.Card(id, r, now), KingdomWar.Type => war.Card(id, r, now), TreasureHunt.Type => hunt.Card(id, r, now), AllianceDuel.Type => duel.Card(id, r, now), MokshaPatam.Type => moksha.Card(id, r), KuberasWheel.Type => wheel.Card(id, r, now), MirrorBrawl.Type => brawl.Card(id, r, now), KurukshetraDraft.Type => draft.Card(id, r, now), RelicLabyrinth.Type => labyrinth.Card(id, r, now), SamudraManthan.Type => manthan.Card(id, r, now), SummonFestival.Type => festival.Card(id, r, now), _ => ("", 0L, 0L, 0),
            };
            return new
            {
                id = r.Id, key = r.Key, type = r.Type, name = r.Name, startUtc = r.Start.ToString("O"), endUtc = r.End.ToString("O"), active = on,
                note = card.Item1, score = card.Item2, goal = card.Item3, claimable = card.Item4, hero = r.Type == SummonFestival.Type ? SummonFestival.Hero(r) : "",
                townHall = EventLevels.On ? EventLevels.Of(r.Type) : 1,
            };
        })),
        tokens = have, frames = war.IsKing(id) ? db.EventClaims(EventBoards.Frames, id).Append(KingdomWar.KingFrame) : db.EventClaims(EventBoards.Frames, id), blessing = KingdomWar.Blessed(db, now) ? KingdomWar.BlessingPercent : 0,
        mails = boards.TakeMail(id),
    });

    // the player's own events: not on the schedule
    IEnumerable<object> First()
    {
        if (tower.Card(id, now) is { } t)
            yield return new
            {
                id = "tower", key = "tower", type = TrimurtiTower.Type, name = TrimurtiTower.Name, startUtc = t.start.ToString("O"), endUtc = t.end.ToString("O"), active = true,
                t.note, t.score, t.goal, t.claimable, hero = "", townHall = 1,
            };
        else if (!EventLevels.Open(db, id, TrimurtiTower.Type))
            yield return new
            {
                id = "tower", key = "tower", type = TrimurtiTower.Type, name = TrimurtiTower.Name, startUtc = now.Date.ToString("O"), endUtc = now.Date.AddDays(7).ToString("O"), active = true,
                note = "", score = 0L, goal = 0L, claimable = 0, hero = "", townHall = EventLevels.Of(TrimurtiTower.Type),
            };
        if (first.Card(id, now) is { } c)
            yield return new
            {
                id = "new_player", key = "new_player", type = NewPlayer.Type, name = "Your First 7 Days", startUtc = c.start.ToString("O"), endUtc = c.end.ToString("O"), active = true,
                c.note, c.score, c.goal, c.claimable, c.hero, townHall = 1,
            };
    }
}).RequireAuthorization();
app.MapPost("/events/new-player/start", (ClaimsPrincipal user, NewPlayer first) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : first.Start(id, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
app.MapPost("/events/new-player", (ClaimsPrincipal user, NewPlayer first) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : first.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Your first 7 days are over" })).RequireAuthorization();
app.MapPost("/events/new-player/claim", (ClaimsPrincipal user, NewPlayer first, NewPlayerClaimBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var now = EventClock.Now;
    List<EventReward>? rewards = null;
    string? error;
    if (!string.IsNullOrEmpty(body.task)) error = first.ClaimTask(id, body.task, now);
    else (rewards, error) = first.ClaimChest(id, body.chest, now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = first.State(id, now), rewards });
}).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/new-player", (ClaimsPrincipal user, NewPlayer first, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized()
        : first.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
app.MapPost("/events/power-surge", (ClaimsPrincipal user, PowerSurge surge) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : surge.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Power Surge is over" })).RequireAuthorization();
app.MapPost("/events/power-surge/claim", (ClaimsPrincipal user, PowerSurge surge, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = surge.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = surge.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// events that are one fight (EventFights.cs): the state, a fight (its record is played in the game), a chest
void MapFightEvent(string path, Func<IServiceProvider, (Func<string, DateTime, object?> state, Func<string, string?, DateTime, (object?, string?)> fight, Func<string, int, DateTime, (List<EventReward>?, string?)> claim)> of)
{
    app.MapPost(path, (ClaimsPrincipal user, IServiceProvider sp) =>
        PlayerId(user) is not { } id ? Results.Unauthorized()
        : of(sp).state(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "This event is over" })).RequireAuthorization();
    app.MapPost(path + "/fight", (ClaimsPrincipal user, IServiceProvider sp, EventFightBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        var (fight, error) = of(sp).fight(id, body.heroesLoadout, EventClock.Now);
        return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = of(sp).state(id, EventClock.Now), fight });
    }).RequireAuthorization();
    app.MapPost(path + "/claim", (ClaimsPrincipal user, IServiceProvider sp, EventPointsBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        var (rewards, error) = of(sp).claim(id, body.points, EventClock.Now);
        return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = of(sp).state(id, EventClock.Now), rewards });
    }).RequireAuthorization();
}
MapFightEvent("/events/bossRush", sp => sp.GetRequiredService<BossRush>() is var e ? (e.State, e.Fight, e.Claim) : default);
MapFightEvent("/events/tandava", sp => sp.GetRequiredService<Tandava>() is var e ? (e.State, e.Fight, e.Claim) : default);
MapFightEvent("/events/tower", sp => sp.GetRequiredService<TrimurtiTower>() is var e ? (e.State, e.Fight, e.Claim) : default);
app.MapPost("/events/divinePath", (ClaimsPrincipal user, DivinePath pass) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : pass.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The season is over" })).RequireAuthorization();
app.MapPost("/events/divinePath/claim", (ClaimsPrincipal user, DivinePath pass, PassClaimBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = pass.Claim(id, body.level, body.divine, body.hero, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = pass.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// shortcut: no real billing yet, so only a development server gives the row away; check the store's receipt here when billing is wired
app.MapPost("/events/divinePath/buy", (ClaimsPrincipal user, DivinePath pass) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : !GameRules.MockPurchases ? Results.BadRequest(new { error = "Purchases aren't available yet" })   // the testers' switch, like the Store
    : pass.Buy(id, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = pass.State(id, EventClock.Now) })).RequireAuthorization();
if (app.Environment.IsDevelopment())
{
    app.MapPost("/debug/events", (ClaimsPrincipal user, EventCheats cheats, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : cheats.Do(id, body.action ?? "") is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { daysAhead = EventClock.DaysAhead })).RequireAuthorization();
    app.MapPost("/debug/divine-path", (ClaimsPrincipal user, DivinePath pass, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : pass.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/dragon", (ClaimsPrincipal user, DragonFeast dragon, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : dragon.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/kingdom-war", (ClaimsPrincipal user, KingdomWar war, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : war.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/knockout", (ClaimsPrincipal user, KingdomKnockout knockout, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : knockout.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/siege", (ClaimsPrincipal user, BarbarianSiege siege, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : siege.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/invasion", (ClaimsPrincipal user, AsuraInvasion invasion, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : invasion.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/treasure-hunt", (ClaimsPrincipal user, TreasureHunt hunt, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : hunt.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/caravan", (ClaimsPrincipal user, Caravans caravans, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : caravans.Debug(id, body.action ?? "") is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/alliance-duel", (ClaimsPrincipal user, AllianceDuel duel, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : duel.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/wheel", (ClaimsPrincipal user, KuberasWheel wheel, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : wheel.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/moksha", (ClaimsPrincipal user, MokshaPatam moksha, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : moksha.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/draft", (ClaimsPrincipal user, KurukshetraDraft draft, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : draft.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/labyrinth", (ClaimsPrincipal user, RelicLabyrinth labyrinth, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : labyrinth.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/festival", (ClaimsPrincipal user, SummonFestival festival, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : festival.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/manthan", (ClaimsPrincipal user, SamudraManthan manthan, NewPlayerDebugBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : manthan.Debug(id, body.action ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/battle-honors", (ClaimsPrincipal user, BattleHonors honors, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : honors.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
    app.MapPost("/debug/tower", (ClaimsPrincipal user, TrimurtiTower tower, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : tower.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
}
app.MapPost("/events/govardhan", (ClaimsPrincipal user, LiftGovardhan hill) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : hill.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Lift Govardhan is over" })).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/govardhan", (ClaimsPrincipal user, LiftGovardhan hill, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized()
        : hill.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
app.MapPost("/events/battleHonors", (ClaimsPrincipal user, BattleHonors honors) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : honors.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Battle Honors is over" })).RequireAuthorization();
app.MapPost("/events/battleHonors/claim", (ClaimsPrincipal user, BattleHonors honors, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = honors.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = honors.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/dragonFeast", (ClaimsPrincipal user, DragonFeast dragon) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : dragon.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "No dragon is near" })).RequireAuthorization();
// Kingdom War: every step answers with the war as it is then; its battle is played over /events/samudraManthan/field
void MapWar(string step, Func<KingdomWar, string, KingdomWarBody, (List<EventReward>? given, string? error)> act) => app.MapPost("/events/kingdomWar" + step, (ClaimsPrincipal user, KingdomWar war, KingdomWarBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = act(war, id, body);
    return error != null ? Results.BadRequest(new { error }) : war.State(id, EventClock.Now) is { } state ? Results.Ok(new { state, rewards }) : Results.BadRequest(new { error = "There is no war now" });
}).RequireAuthorization();
MapWar("", (_, _, _) => (null, null));
MapWar("/vote", (w, id, b) => (null, w.Vote(id, b.candidate, EventClock.Now)));
MapWar("/sign", (w, id, b) => (null, w.SignUp(id, b.join, EventClock.Now)));
MapWar("/pick", (w, id, b) => (null, w.Pick(id, b.fighters, b.subs, b.slot, EventClock.Now)));
MapWar("/claim", (w, id, b) => w.Claim(id, b.points, EventClock.Now));
MapWar("/reward", (w, id, _) => w.Reward(id, EventClock.Now));
// Kingdom Knockout: every step answers with the tournament as it is then
void MapKnockout<T>(string step, Func<KingdomKnockout, string, T, string?> act) => app.MapPost("/events/kingdomKnockout" + step, (ClaimsPrincipal user, KingdomKnockout knockout, T body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : act(knockout, id, body) is { } error ? Results.BadRequest(new { error })
    : knockout.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The knockout is over" })).RequireAuthorization();
MapKnockout<EventFightBody>("", (_, _, _) => null);
MapKnockout<EventFightBody>("/team", (k, id, b) => k.SetTeam(id, b.heroesLoadout, EventClock.Now));
MapKnockout<KnockoutBetBody>("/bet", (k, id, b) => k.Bet(id, b.round, b.slot, b.side, b.amount, EventClock.Now));
app.MapPost("/events/laurel-shop", (ClaimsPrincipal user, KingdomKnockout knockout) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : Results.Ok(new { state = knockout.Shop(id, EventClock.Now) })).RequireAuthorization();
app.MapPost("/events/laurel-shop/buy", (ClaimsPrincipal user, KingdomKnockout knockout, TokenBuyBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = knockout.Buy(id, body.id, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = knockout.Shop(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/barbarianSiege", (ClaimsPrincipal user, BarbarianSiege siege) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : siege.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "No siege is planned" })).RequireAuthorization();
app.MapPost("/events/barbarianSiege/choose", (ClaimsPrincipal user, BarbarianSiege siege, InvasionChooseBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    if (!DateTime.TryParse(body.startUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var start)) return Results.BadRequest(new { error = "Choose a time" });
    return siege.Choose(id, body.day ?? "", start, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = siege.State(id, EventClock.Now) });
}).RequireAuthorization();
app.MapPost("/events/barbarianSiege/claim", (ClaimsPrincipal user, BarbarianSiege siege, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = siege.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = siege.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/asuraInvasion", (ClaimsPrincipal user, AsuraInvasion invasion) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : invasion.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "No invasion is planned" })).RequireAuthorization();
app.MapPost("/events/asuraInvasion/choose", (ClaimsPrincipal user, AsuraInvasion invasion, InvasionChooseBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    if (!DateTime.TryParse(body.startUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var start)) return Results.BadRequest(new { error = "Choose a time" });
    return invasion.Choose(id, body.day ?? "", start, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = invasion.State(id, EventClock.Now) });
}).RequireAuthorization();
app.MapPost("/events/asuraInvasion/claim", (ClaimsPrincipal user, AsuraInvasion invasion, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = invasion.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = invasion.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/allianceDuel", (ClaimsPrincipal user, AllianceDuel duel) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : duel.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The Alliance Duel is over" })).RequireAuthorization();
app.MapPost("/events/allianceDuel/claim", (ClaimsPrincipal user, AllianceDuel duel, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = duel.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = duel.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// Kurukshetra Draft: every step answers with the run as it is then
void MapDraft(string step, Func<KurukshetraDraft, string, DraftBody, string?> act) => app.MapPost("/events/kurukshetraDraft" + step, (ClaimsPrincipal user, KurukshetraDraft draft, DraftBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : act(draft, id, body) is { } error ? Results.BadRequest(new { error })
    : draft.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Kurukshetra Draft is over" })).RequireAuthorization();
MapDraft("", (_, _, _) => null);
MapDraft("/start", (d, id, _) => d.Start(id, EventClock.Now));
MapDraft("/pick", (d, id, b) => d.Pick(id, b.index, EventClock.Now));
MapDraft("/place", (d, id, b) => d.Place(id, b.heroesLoadout, EventClock.Now));
MapDraft("/upgrade", (d, id, b) => d.Take(id, b.index, b.hero, EventClock.Now));
MapDraft("/stop", (d, id, _) => d.Stop(id, EventClock.Now));
app.MapPost("/events/kurukshetraDraft/fight", (ClaimsPrincipal user, KurukshetraDraft draft) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (fight, error) = draft.Fight(id, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = draft.State(id, EventClock.Now), fight });
}).RequireAuthorization();
app.MapPost("/events/kurukshetraDraft/reward", (ClaimsPrincipal user, KurukshetraDraft draft, DraftBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = draft.Reward(id, body.hero, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = draft.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// Relic Labyrinth: every step answers with the run as it is then
void MapLabyrinth(string step, Func<RelicLabyrinth, string, LabyrinthBody, string?> act) => app.MapPost("/events/relicLabyrinth" + step, (ClaimsPrincipal user, RelicLabyrinth labyrinth, LabyrinthBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : act(labyrinth, id, body) is { } error ? Results.BadRequest(new { error })
    : labyrinth.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Relic Labyrinth is over" })).RequireAuthorization();
MapLabyrinth("", (_, _, _) => null);
MapLabyrinth("/start", (l, id, b) => l.Start(id, b.heroes, EventClock.Now));
MapLabyrinth("/enter", (l, id, b) => l.Enter(id, b.index, EventClock.Now));
MapLabyrinth("/relic", (l, id, b) => l.TakeRelic(id, b.index, EventClock.Now));
MapLabyrinth("/buy", (l, id, b) => l.Buy(id, b.index, b.hero, EventClock.Now));
MapLabyrinth("/leave", (l, id, _) => l.Leave(id, EventClock.Now));
MapLabyrinth("/stop", (l, id, _) => l.Stop(id, EventClock.Now));
app.MapPost("/events/relicLabyrinth/fight", (ClaimsPrincipal user, RelicLabyrinth labyrinth, LabyrinthBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (fight, error) = labyrinth.Fight(id, body.heroesLoadout, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = labyrinth.State(id, EventClock.Now), fight });
}).RequireAuthorization();
// the summon festival: a second banner at the Shrine
app.MapPost("/events/summonFestival", (ClaimsPrincipal user, SummonFestival festival) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : festival.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The festival is over" })).RequireAuthorization();
app.MapPost("/events/summonFestival/summon", (ClaimsPrincipal user, SummonFestival festival, FestivalBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (result, error) = festival.Summon(id, body.pulls, EventClock.Now);
    return result == null ? Results.BadRequest(new { error }) : Results.Ok(new { state = festival.State(id, EventClock.Now), summon = GachaSummonJson(result) });
}).RequireAuthorization();
app.MapPost("/events/summonFestival/claim", (ClaimsPrincipal user, SummonFestival festival, FestivalBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = festival.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = festival.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// Samudra Manthan: sign-up answers with the event, the battlefield with the field
foreach (string step in new[] { "", "join", "leave", "vote", "time" })
    app.MapPost("/events/samudraManthan" + (step == "" ? "" : "/" + step), (ClaimsPrincipal user, SamudraManthan manthan, ManthanBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized() : step != "" && manthan.SignUp(id, step, body.battle, body.slot, EventClock.Now) is { } error ? Results.BadRequest(new { error })
        : manthan.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Samudra Manthan is over" })).RequireAuthorization();
foreach (string step in new[] { "", "enter", "squads", "send", "recall", "teleport", "chat" })
    app.MapPost("/events/samudraManthan/field" + (step == "" ? "" : "/" + step), (ClaimsPrincipal user, SamudraManthan manthan, ManthanBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        var (field, error) = manthan.Field(id, step, body, EventClock.Now);
        return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { field });
    }).RequireAuthorization();
app.MapPost("/events/samudraManthan/reward", (ClaimsPrincipal user, SamudraManthan manthan, ManthanBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = manthan.Reward(id, body.id ?? "", EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = manthan.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/relicLabyrinth/reward", (ClaimsPrincipal user, RelicLabyrinth labyrinth) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = labyrinth.Reward(id, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = labyrinth.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
app.MapPost("/events/mirrorBrawl", (ClaimsPrincipal user, MirrorBrawl brawl) => BrawlReply(PlayerId(user), brawl, null)).RequireAuthorization();
app.MapPost("/events/mirrorBrawl/team", (ClaimsPrincipal user, MirrorBrawl brawl, BrawlTeamBody body) => BrawlReply(PlayerId(user), brawl, id => brawl.Save(id, body.heroesLoadout, EventClock.Now))).RequireAuthorization();
app.MapPost("/events/mirrorBrawl/reroll", (ClaimsPrincipal user, MirrorBrawl brawl) => BrawlReply(PlayerId(user), brawl, id => brawl.Reroll(id, EventClock.Now))).RequireAuthorization();
app.MapPost("/events/mirrorBrawl/fight", (ClaimsPrincipal user, MirrorBrawl brawl, BrawlFightBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (fight, error) = brawl.Fight(id, body.foe, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = brawl.State(id, EventClock.Now), fight });
}).RequireAuthorization();
app.MapPost("/events/mirrorBrawl/claim", (ClaimsPrincipal user, MirrorBrawl brawl, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = brawl.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = brawl.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
static IResult BrawlReply(string? id, MirrorBrawl brawl, Func<string, string?>? act) =>
    id == null ? Results.Unauthorized() : act?.Invoke(id) is { } error ? Results.BadRequest(new { error })
    : brawl.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Mirror Brawl is over" });
app.MapPost("/events/mokshaPatam", (ClaimsPrincipal user, MokshaPatam moksha) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : moksha.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "Moksha Patam is over" })).RequireAuthorization();
app.MapPost("/events/mokshaPatam/roll", (ClaimsPrincipal user, MokshaPatam moksha) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (roll, error) = moksha.Roll(id, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = moksha.State(id, EventClock.Now), roll });
}).RequireAuthorization();
app.MapPost("/events/mokshaPatam/buy", (ClaimsPrincipal user, MokshaPatam moksha, MokshaBuyBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : moksha.Buy(id, body.with ?? "", EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = moksha.State(id, EventClock.Now) })).RequireAuthorization();
app.MapPost("/events/kuberasWheel", (ClaimsPrincipal user, KuberasWheel wheel) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : wheel.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The wheel has stopped" })).RequireAuthorization();
app.MapPost("/events/kuberasWheel/spin", (ClaimsPrincipal user, KuberasWheel wheel, WheelSpinBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (spins, error) = wheel.Spin(id, body.count, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = wheel.State(id, EventClock.Now), spins });
}).RequireAuthorization();
app.MapPost("/events/kuberasWheel/claim", (ClaimsPrincipal user, KuberasWheel wheel, EventPointsBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = wheel.Claim(id, body.points, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = wheel.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
// the map asks this every few seconds while a hunt runs: no hunt is an answer, not an error
app.MapPost("/events/treasureHunt", (ClaimsPrincipal user, TreasureHunt hunt) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : Results.Ok(new { state = hunt.State(id, EventClock.Now) })).RequireAuthorization();
app.MapPost("/events/treasureHunt/scout", (ClaimsPrincipal user, TreasureHunt hunt, ScoutBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : hunt.Scout(id, body.targetId ?? "") is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
app.MapPost("/events/quiz", (ClaimsPrincipal user, MythQuiz quiz) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : quiz.State(id, EventClock.Now) is { } state ? Results.Ok(new { state }) : Results.BadRequest(new { error = "The Myth Quiz is over" })).RequireAuthorization();
app.MapPost("/events/quiz/answer", (ClaimsPrincipal user, MythQuiz quiz, QuizAnswerBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = quiz.Answer(id, body.choice, EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = quiz.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/quiz-again", (ClaimsPrincipal user, MythQuiz quiz) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        quiz.Forget(id, EventClock.Now);
        return Results.Ok();
    }).RequireAuthorization();
app.MapPost("/events/token-shop", (ClaimsPrincipal user, TokenShop shop) =>
    PlayerId(user) is { } id ? Results.Ok(new { state = shop.State(id, EventClock.Now) }) : Results.Unauthorized()).RequireAuthorization();
app.MapPost("/events/token-shop/buy", (ClaimsPrincipal user, TokenShop shop, TokenBuyBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = shop.Buy(id, body.id ?? "", EventClock.Now);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = shop.State(id, EventClock.Now), rewards });
}).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/tokens", (ClaimsPrincipal user, TokenShop shop, EventPointsBody body) =>
        PlayerId(user) is { } id && shop.Add(id, body.points, EventClock.Now) ? Results.Ok() : Results.BadRequest(new { error = "not_added" })).RequireAuthorization();
// actions that still happen in the game (Activity.Reported)
app.MapPost("/activity/report", (ClaimsPrincipal user, GameDatabase db, ActivityBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : Activity.FromGame(db, id, body.kind ?? "", body.amount) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
if (app.Environment.IsDevelopment())   // tests: any activity, as if the server had carried it out
    app.MapPost("/debug/activity", (ClaimsPrincipal user, GameDatabase db, ActivityBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        Activity.Report(db, id, body.kind ?? "", body.amount);
        return Results.Ok();
    }).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/event-points", (ClaimsPrincipal user, PowerSurge surge, EventPointsBody body) =>
        PlayerId(user) is not { } id ? Results.Unauthorized()
        : surge.Debug(id, body.points, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();
if (app.Environment.IsDevelopment())
    app.MapPost("/debug/event", (EventDebugBody body) =>
        EventSchedule.Force(body.id ?? "", body.action ?? "", body.days, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok()).RequireAuthorization();

app.MapPost("/gacha/summon", (ClaimsPrincipal user, GachaService gacha, GameDatabase db, GachaSummonBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var req = new GachaService.GachaSummonRequest(
        body.pulls, body.coinCost, body.shrineLevel,
        body.forcedHero, body.forcedHeroShards, body.forcedSkillShards);
    var (ok, res, error) = gacha.Summon(id, req);
    if (ok) db.LogEvent(id, "summon", body.pulls.ToString());
    if (!ok) return error switch
    {
        "insufficient_coins" => Results.Conflict(new { error }),
        "cost_mismatch" or "invalid_pulls" or "empty_pool" or "summon_disabled" or "not_ready" =>
            Results.BadRequest(new { error }),
        _ => Results.BadRequest(new { error = error ?? "failed" }),
    };
    return Results.Ok(GachaSummonJson(res!));
}).RequireAuthorization();

// rewards the server decides (Docs/ServerRewards.md): the sign-in calendar
app.MapGet("/rewards/signin", (ClaimsPrincipal user, GameDatabase db, int? tzMinutes) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var local = SignInRewards.LocalNow(tzMinutes ?? 0);
    return Results.Ok(new { month = local.ToString("yyyy-MM"), today = local.Day, claimed = SignInRewards.ClaimedDays(db, id, local) });
}).RequireAuthorization();

app.MapPost("/rewards/signin", (ClaimsPrincipal user, GameDatabase db, SignInClaimBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = SignInRewards.Claim(db, id, body.day, body.tzMinutes);
    var claimed = SignInRewards.ClaimedDays(db, id, SignInRewards.LocalNow(body.tzMinutes));
    if (error != null) return Results.BadRequest(new { error, claimed });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)), claimed });
}).RequireAuthorization();

// The 7-day beginner login (RetentionPlan step 4)
app.MapGet("/rewards/beginner", (ClaimsPrincipal user, GameDatabase db, int? tzMinutes) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(BeginnerLogin.Of(db, id, SignInRewards.LocalNow(tzMinutes ?? 0)));
}).RequireAuthorization();

app.MapPost("/rewards/beginner", (ClaimsPrincipal user, GameDatabase db, SignInClaimBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var local = SignInRewards.LocalNow(body.tzMinutes);
    var (rewards, error) = BeginnerLogin.Claim(db, id, local);
    if (error != null) return Results.BadRequest(new { error, state = BeginnerLogin.Of(db, id, local) });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)), state = BeginnerLogin.Of(db, id, local) });
}).RequireAuthorization();

app.MapPost("/rewards/tutorial/skip", (ClaimsPrincipal user, GameDatabase db, EventBoards boards) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : SkippedTutorial.SkipNow(db, boards, id) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { skipped = true })).RequireAuthorization();
app.MapPost("/rewards/tutorial", (ClaimsPrincipal user, GameDatabase db, TutorialClaimBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = TutorialRewards.Claim(db, id, body.gift ?? "", body.step, body.pulls, body.heroes);
    if (error != null) return Results.BadRequest(new { error });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)) });
}).RequireAuthorization();

// daily, weekly and story quests: the server counts, the device claims (Docs/ServerRewards.md step 4)
app.MapGet("/quests", (ClaimsPrincipal user, QuestRewards quests, int? tzMinutes) =>
    PlayerId(user) is { } id ? Results.Ok(new { state = quests.State(id, tzMinutes ?? 0) }) : Results.Unauthorized()).RequireAuthorization();

IResult QuestReply(string? id, GameDatabase db, QuestRewards quests, int tz, Func<string, (List<GachaService.GachaResultWire>? rewards, string? error)> claim)
{
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = claim(id);
    var state = quests.State(id, tz);
    if (error != null) return Results.BadRequest(new { error, state });
    return Results.Ok(new { state, claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)) });
}
app.MapPost("/quests/claim", (ClaimsPrincipal user, GameDatabase db, QuestRewards quests, QuestClaimBody body) =>
    QuestReply(PlayerId(user), db, quests, body.tzMinutes, id => quests.Claim(id, body.tab ?? "", body.id ?? "", body.tzMinutes))).RequireAuthorization();
app.MapPost("/quests/chest", (ClaimsPrincipal user, GameDatabase db, QuestRewards quests, QuestClaimBody body) =>
    QuestReply(PlayerId(user), db, quests, body.tzMinutes, id => quests.OpenChest(id, body.tab ?? "", body.index, body.tzMinutes))).RequireAuthorization();

// the Store and Deals: the server sells and pays (Docs/ServerRewards.md step 6; purchases mocked)
IResult StoreReply(string? id, GameDatabase db, StoreService store, int tz, Func<string, (List<GachaService.GachaResultWire>? paid, string? error)> act)
{
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (paid, error) = act(id);
    var state = store.Get(id, tz);
    if (error != null) return Results.BadRequest(new { error, state });
    return Results.Ok(new { state, claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, paid!)) });
}
app.MapGet("/store", (ClaimsPrincipal user, StoreService store, int? tzMinutes) =>
    PlayerId(user) is { } id ? Results.Ok(new { state = store.Get(id, tzMinutes ?? 0) }) : Results.Unauthorized()).RequireAuthorization();
app.MapPost("/store/buy", (ClaimsPrincipal user, GameDatabase db, StoreService store, StoreBody body) =>
    StoreReply(PlayerId(user), db, store, body.tzMinutes, id => store.Buy(id, body.kind ?? "", body.id ?? "", body.tzMinutes, body.playerLevel))).RequireAuthorization();
app.MapPost("/store/collect", (ClaimsPrincipal user, GameDatabase db, StoreService store, StoreBody body) =>
    StoreReply(PlayerId(user), db, store, body.tzMinutes, id => store.Collect(id, body.id ?? "", body.tzMinutes))).RequireAuthorization();
app.MapPost("/store/ad", (ClaimsPrincipal user, GameDatabase db, StoreService store, StoreBody body) =>
    StoreReply(PlayerId(user), db, store, body.tzMinutes, id => store.Ad(id, body.id ?? "", body.tzMinutes))).RequireAuthorization();
app.MapPost("/store/gift", (ClaimsPrincipal user, GameDatabase db, StoreService store, StoreBody body) =>
    StoreReply(PlayerId(user), db, store, body.tzMinutes, id => store.Gift(id, body.tzMinutes))).RequireAuthorization();
app.MapPost("/store/gift-hero", (ClaimsPrincipal user, StoreService store, StoreBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : store.SetGiftHero(id, body.id ?? "") is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = store.Get(id, body.tzMinutes) })).RequireAuthorization();

app.MapGet("/rewards/townhall", (ClaimsPrincipal user, GameDatabase db) =>
    PlayerId(user) is { } id ? Results.Ok(new { claimed = TownHallRewards.Claimed(db, id) }) : Results.Unauthorized()).RequireAuthorization();

app.MapPost("/rewards/townhall", (ClaimsPrincipal user, GameDatabase db, TownBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = TownHallRewards.Claim(db, id, body.id ?? "");
    if (error != null) return Results.BadRequest(new { error });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)) });
}).RequireAuthorization();

// campaign fights on the server (Docs/ServerRewards.md step 2): the fight, its pay, the stars and the cleared level
app.MapPost("/campaign/fight", (ClaimsPrincipal user, CampaignFights campaign, GameDatabase db, CampaignFightBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (reply, error) = campaign.Fight(id, body.level, body.heroesLoadout);
    // the wallet and the heroes in the shapes the game reads (it replaces its own with them)
    return error == null ? Results.Ok(new { fight = reply, wallet = WalletJson(db.GetWallet(id)!.Value), heroes = HeroesJson(db.GetHeroes(id)!.Value) }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/campaign/chest", (ClaimsPrincipal user, CampaignFights campaign, GameDatabase db, CampaignFightBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (coins, error) = campaign.OpenChest(id, body.level);
    return error == null ? Results.Ok(new { coins, wallet = WalletJson(db.GetWallet(id)!.Value) }) : Results.BadRequest(new { error });
}).RequireAuthorization();

// the Arena on the server (Docs/ServerRewards.md step 3a): one ladder per kingdom a week
static IResult ArenaReply(ClaimsPrincipal user, Func<string, (object? reply, string? error)> act) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : act(id) is var (reply, error) && error == null ? Results.Ok(reply) : Results.BadRequest(new { error });
app.MapGet("/arena", (ClaimsPrincipal user, ArenaService arena) => ArenaReply(user, arena.State)).RequireAuthorization();
app.MapPost("/arena/lineup", (ClaimsPrincipal user, ArenaService arena, EventFightBody body) => ArenaReply(user, id => arena.SetLineup(id, body.heroesLoadout))).RequireAuthorization();
app.MapPost("/arena/reroll", (ClaimsPrincipal user, ArenaService arena) => ArenaReply(user, arena.Reroll)).RequireAuthorization();
app.MapPost("/arena/extra-attack", (ClaimsPrincipal user, ArenaService arena) => ArenaReply(user, arena.BuyAttack)).RequireAuthorization();
app.MapPost("/arena/fight", (ClaimsPrincipal user, ArenaService arena, ArenaFightBody body) => ArenaReply(user, id => arena.Fight(id, body.foe ?? ""))).RequireAuthorization();
app.MapPost("/arena/chest", (ClaimsPrincipal user, ArenaService arena, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    // ready before the chest is taken: the answer carries the wallet, heroes and skills
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = arena.ClaimChest(id);
    if (error != null) return Results.BadRequest(new { error });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)) });
}).RequireAuthorization();

// Unranked and Ranked PvP on the server (Docs/ServerRewards.md step 3b): one ladder per kingdom a month
app.MapGet("/pvp", (ClaimsPrincipal user, PvpService pvp) => ArenaReply(user, pvp.State)).RequireAuthorization();
app.MapPost("/pvp/lineup", (ClaimsPrincipal user, PvpService pvp, PvpBody body) => ArenaReply(user, id => pvp.SetLineup(id, body.ranked, body.heroesLoadout))).RequireAuthorization();
app.MapPost("/pvp/fight", (ClaimsPrincipal user, PvpService pvp, PvpBody body) => ArenaReply(user, id => pvp.Quick(id, body.ranked))).RequireAuthorization();
app.MapPost("/pvp/tournament/open", (ClaimsPrincipal user, PvpService pvp, PvpBody body) => ArenaReply(user, id => pvp.OpenTourney(id, body.ranked))).RequireAuthorization();
app.MapPost("/pvp/tournament/fight", (ClaimsPrincipal user, PvpService pvp) => ArenaReply(user, pvp.TourneyFight)).RequireAuthorization();
app.MapPost("/pvp/tournament/forfeit", (ClaimsPrincipal user, PvpService pvp) => ArenaReply(user, pvp.Forfeit)).RequireAuthorization();
app.MapPost("/pvp/chest", (ClaimsPrincipal user, PvpService pvp, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    if (!db.WalletReady(id) || !db.PlayerHeroesSeededPublic(id) || db.GetSkills(id) == null) return Results.BadRequest(new { error = "not_ready" });
    var (rewards, error) = pvp.ClaimChest(id);
    if (error != null) return Results.BadRequest(new { error });
    return Results.Ok(new { claim = GachaSummonJson(new GachaService.GachaSummonResponse(db.GetWallet(id)!.Value, db.GetHeroes(id)!.Value, db.GetSkills(id)!.Value, rewards!)) });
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

if (app.Environment.IsDevelopment())
    app.MapPost("/debug/kingdom", (ClaimsPrincipal user, GameDatabase db, WorldAllianceService alliances, NewPlayerDebugBody body) =>
    {
        if (PlayerId(user) is not { } id) return Results.Unauthorized();
        if (body.action is not ("new" or "first")) return Results.BadRequest(new { error = "unknown_action" });
        alliances.Leave(id);
        return Results.Ok(new { kingdom = Kingdom.Name(db.DebugMoveKingdom(id, body.action == "new")) });
    }).RequireAuthorization();
// The player's kingdom and castle.
app.MapGet("/world/shard", (ClaimsPrincipal user, GameDatabase db, WorldMapService map) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    map.EnsurePlayerCastle(id, GameDatabase.DefaultShardId);
    var castle = db.GetWorldCastle(id);
    var mine = db.GetPlayerCastle(id);
    return Results.Ok(new
    {
        shardId = Kingdom.Id,
        kingdom = Kingdom.Name(Kingdom.Id),
        serverTime = DateTime.UtcNow.ToString("O"),
        playerId = id,
        online = true,
        castle = new
        {
            honor = castle?.Honor ?? 0,
            defencePoints = castle?.DefencePoints ?? 0,
            x = castle?.X ?? -1,
            y = castle?.Y ?? -1,
            shieldUntilUtc = db.CastleShieldUntil(id)?.ToString("O") ?? "",
            hitsJson = mine?.HitsJson ?? "[]",
            dousedUtc = mine?.DousedUtc ?? "",
        },
        down = db.HeroesDown(id, DateTime.UtcNow).Select(d => new { hero = d.Key, untilUtc = d.Value.ToString("O") }),
    });
}).RequireAuthorization();

app.MapGet("/world/map", (ClaimsPrincipal user, WorldMapService map) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    map.EnsurePlayerCastle(id, GameDatabase.DefaultShardId);
    return Results.Ok(map.Map(GameDatabase.DefaultShardId, id));
}).RequireAuthorization();

app.MapPost("/world/castle/profile", (ClaimsPrincipal user, WorldMapService map, GameDatabase db, BarbarianSiege siege, CastleProfileBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    siege.UpkeepFor(id, EventClock.Now);   // the waves until now meet the defence as it was
    db.EnsureWorldCastleRow(id);   // the profile only: the castle is placed when the player first opens the World Map
    var error = map.SaveProfile(id, body);
    return error == null ? Results.Ok(new { ok = true }) : Results.BadRequest(new { error });
}).RequireAuthorization();

// The gems are spent through /wallet/spend, like the device's other purchases; this only tells the other players.
app.MapPost("/world/castle/douse", (ClaimsPrincipal user, GameDatabase db) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    db.SetCastleDoused(id, DateTime.UtcNow);
    return Results.Ok(new { ok = true });
}).RequireAuthorization();

app.MapPost("/world/teleport", (ClaimsPrincipal user, WorldMapService map, TeleportBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var error = map.Teleport(id, GameDatabase.DefaultShardId, body.x, body.y, body.index);
    return error == null ? Results.Ok(new { ok = true, body.x, body.y }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/world/building/defend", (ClaimsPrincipal user, WorldBuildingFightService buildings, BuildingDefendBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (error, defenders) = buildings.Defend(id, body.buildingId, body.lineup, body.power);
    return error == null ? Results.Ok(new { defenders }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/world/building/remove", (ClaimsPrincipal user, WorldBuildingFightService buildings, BuildingRemoveBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (error, defenders) = buildings.RemoveDefender(id, body.buildingId, body.index);
    return error == null ? Results.Ok(new { defenders }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/world/shop/buy", (ClaimsPrincipal user, WorldShopService shop, ShopBuyBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var res = shop.Buy(id, body.index);
    return res.error == null ? Results.Ok(res) : Results.BadRequest(new { res.error });
}).RequireAuthorization();

app.MapPost("/world/heal", (ClaimsPrincipal user, WorldShopService shop, HealBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var error = shop.HealAll(id, string.IsNullOrWhiteSpace(body.hero) ? null : body.hero);
    return error == null ? Results.Ok(new { ok = true }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapGet("/world/chat", (ClaimsPrincipal user, WorldChatService chat, string? shardId, string? channel, string? allianceTag, long sinceId) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(chat.Fetch(id, shardId, channel, allianceTag, sinceId));
}).RequireAuthorization();

app.MapPost("/world/chat/send", (ClaimsPrincipal user, WorldChatService chat, ShardChatSendRequest body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, msg, error) = chat.Send(id, body);
    return ok ? Results.Ok(msg) : Results.BadRequest(new { error });
}).RequireAuthorization();

// The idle chest (RetentionPlan step 2): fills while away, up to the cap; the server pays it
// civilizations (Docs/Civilizations.md): the state and the list, the first choice, a later change
app.MapPost("/civ", (ClaimsPrincipal user, GameDatabase db) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : Results.Ok(Civilizations.State(db, id, EventClock.Now))).RequireAuthorization();
app.MapPost("/civ/choose", (ClaimsPrincipal user, GameDatabase db, EventBoards boards, CivBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    if (Civilizations.Choose(db, id, body.civ, EventClock.Now) is { } error) return Results.BadRequest(new { error });
    if (Civilizations.Get(body.civ) is { } civ) SkippedTutorial.MailIfSkipped(db, boards, id, civ);   // tutorial off: its gifts by letter
    return Results.Ok(Civilizations.State(db, id, EventClock.Now));
}).RequireAuthorization();
app.MapPost("/civ/change", (ClaimsPrincipal user, GameDatabase db, CivBody body) =>
    PlayerId(user) is not { } id ? Results.Unauthorized()
    : Civilizations.Change(db, id, body.civ, EventClock.Now) is { } error ? Results.BadRequest(new { error }) : Results.Ok(new { state = Civilizations.State(db, id, EventClock.Now), wallet = WalletJson(db.GetWallet(id)!.Value) })).RequireAuthorization();

// the main quest line (Docs/RetentionPlan.md 5b): the current goal, and its claim
app.MapPost("/quests/main", (ClaimsPrincipal user, MainQuest main) =>
    PlayerId(user) is not { } id ? Results.Unauthorized() : Results.Ok(main.State(id))).RequireAuthorization();
app.MapPost("/quests/main/skip", (ClaimsPrincipal user, MainQuest main, MainQuestClaimBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = main.Skip(id, body.index);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = main.State(id), rewards });
}).RequireAuthorization();
app.MapPost("/quests/main/claim", (ClaimsPrincipal user, MainQuest main, MainQuestClaimBody body) =>
{
    if (PlayerId(user) is not { } id) return Results.Unauthorized();
    var (rewards, error) = main.Claim(id, body.index);
    return error != null ? Results.BadRequest(new { error }) : Results.Ok(new { state = main.State(id), rewards });
}).RequireAuthorization();

app.MapGet("/idle", (ClaimsPrincipal user, IdleChest idle) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(idle.State(id, EventClock.Now));
}).RequireAuthorization();

app.MapPost("/idle/claim", (ClaimsPrincipal user, IdleChest idle) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (paid, wallet, error) = idle.Claim(id, EventClock.Now);
    return error == null ? Results.Ok(new { paid, wallet = WalletJson(wallet!.Value), next = idle.State(id, EventClock.Now) }) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapGet("/world/dm", (ClaimsPrincipal user, WorldPrivateChatService dm, long sinceId) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(dm.Fetch(id, sinceId));
}).RequireAuthorization();

app.MapPost("/world/dm/send", (ClaimsPrincipal user, WorldPrivateChatService dm, PrivateChatSendRequest body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (msg, error) = dm.Send(id, body);
    return msg != null ? Results.Ok(msg) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapGet("/world/marches", (ClaimsPrincipal user, WorldMarchService marches) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(marches.Tick(id));
}).RequireAuthorization();

app.MapPost("/world/tick", (ClaimsPrincipal user, WorldMarchService marches) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    return Results.Ok(marches.Tick(id));
}).RequireAuthorization();

app.MapPost("/world/scout", (ClaimsPrincipal user, WorldScoutService scout, ScoutBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, result, error) = scout.Scout(id, body.targetId);
    return ok ? Results.Ok(result) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/world/march/start", (ClaimsPrincipal user, WorldMarchService marches, MarchStartRequest body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, march, error) = marches.Start(id, body);
    return ok ? Results.Ok(march) : Results.BadRequest(new { error });
}).RequireAuthorization();

// a kept fight (MatchRecord) to watch again
app.MapGet("/world/replay/{id}", (ClaimsPrincipal user, GameDatabase db, string id) =>
    PlayerId(user) == null ? Results.Unauthorized()
    : db.GetReplay(id) is { } json ? Results.Text(json, "application/json") : Results.NotFound()).RequireAuthorization();

// a new order for a squad camping on a tile: march on from there (attack, guard, another tile), or targetId "" = come home now
app.MapPost("/world/march/order", (ClaimsPrincipal user, WorldMarchService marches, MarchOrderBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (march, error) = marches.Order(id, body.marchId ?? "", body.targetId ?? "");
    return error == null ? Results.Ok(march) : Results.BadRequest(new { error });
}).RequireAuthorization();

app.MapPost("/world/march/cancel-rally", (ClaimsPrincipal user, WorldMarchService marches, MarchIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var error = marches.CancelRally(id, body.marchId ?? "");
    return error == null ? Results.Ok(new { ok = true }) : Results.BadRequest(new { error });
}).RequireAuthorization();

// Step 6.1: alliances. Errors are player-facing sentences.
app.MapGet("/alliance", (ClaimsPrincipal user, WorldAllianceService al) =>
    PlayerId(user) is { } id ? Results.Ok(al.State(id)) : Results.Unauthorized()).RequireAuthorization();
app.MapGet("/alliance/browse", (ClaimsPrincipal user, WorldAllianceService al) =>
    PlayerId(user) is { } id ? Results.Ok(al.Browse(id)) : Results.Unauthorized()).RequireAuthorization();
app.MapPost("/alliance/create", (ClaimsPrincipal user, WorldAllianceService al, AllianceCreateBody body) =>
    AllianceReply(user, al, id => al.Create(id, body))).RequireAuthorization();
app.MapPost("/alliance/join", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Join(id, body.allianceId ?? "", out _))).RequireAuthorization();
// The game's "Reset all game data" debug button also forgets this player on the server (only the caller's own data):
// Development, and the hosted testers' server (SelfReset=true in deploy/docker-compose.yml)
if (app.Configuration.GetValue("SelfReset", app.Environment.IsDevelopment()))
    app.MapPost("/debug/reset-me", (ClaimsPrincipal user, WorldAllianceService al, GameDatabase db) =>
    {
        var id = PlayerId(user);
        if (id == null) return Results.Unauthorized();
        al.Leave(id);   // hands the alliance over (or deletes it) like a normal leave; "not in an alliance" is fine
        return Results.Ok(new { rows = db.ResetPlayer(id) });
    }).RequireAuthorization();

app.MapPost("/alliance/leave", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, al.Leave)).RequireAuthorization();
app.MapPost("/alliance/settings", (ClaimsPrincipal user, WorldAllianceService al, AllianceSettingsBody body) =>
    AllianceReply(user, al, id => al.UpdateSettings(id, body))).RequireAuthorization();
app.MapPost("/alliance/accept", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Accept(id, body.playerId ?? ""))).RequireAuthorization();
app.MapPost("/alliance/reject", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Reject(id, body.playerId ?? ""))).RequireAuthorization();
app.MapPost("/alliance/promote", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Promote(id, body.playerId ?? ""))).RequireAuthorization();
app.MapPost("/alliance/demote", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Demote(id, body.playerId ?? ""))).RequireAuthorization();
app.MapPost("/alliance/kick", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Kick(id, body.playerId ?? ""))).RequireAuthorization();
// Step 6.2: help requests and shard donations.
app.MapPost("/alliance/help/ask", (ClaimsPrincipal user, WorldAllianceService al, AllianceHelpAskBody body) =>
    AllianceReply(user, al, id => al.AskHelp(id, body))).RequireAuthorization();
app.MapPost("/alliance/help", (ClaimsPrincipal user, WorldAllianceService al, AllianceRequestBody body) =>
    AllianceReply(user, al, id => al.Help(id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/alliance/help/all", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, id => al.HelpAll(id, out _))).RequireAuthorization();
app.MapPost("/alliance/help/close", (ClaimsPrincipal user, WorldAllianceService al, AllianceRequestBody body) =>
    AllianceReply(user, al, id => al.CloseHelp(id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/alliance/shards/ask", (ClaimsPrincipal user, WorldAllianceService al, AllianceShardAskBody body) =>
    AllianceReply(user, al, id => al.RequestShards(id, body))).RequireAuthorization();
app.MapPost("/alliance/shards/donate", (ClaimsPrincipal user, WorldAllianceService al, AllianceRequestBody body) =>
    AllianceReply(user, al, id => al.Donate(id, body.id ?? ""))).RequireAuthorization();

// Steps 6.3-6.5: alliance economy, boss, expedition, lending, wars.
app.MapPost("/alliance/checkin", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, id => al.CheckIn(id))).RequireAuthorization();
app.MapPost("/alliance/win", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, id => al.ReportWin(id))).RequireAuthorization();
app.MapPost("/alliance/quest/claim", (ClaimsPrincipal user, WorldAllianceService al, AllianceAmountBody body) =>
    AllianceReply(user, al, id => al.ClaimQuest(id, body.index))).RequireAuthorization();
app.MapPost("/alliance/shop/buy", (ClaimsPrincipal user, WorldAllianceService al, AllianceAmountBody body) =>
    AllianceReply(user, al, id => al.Buy(id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/alliance/research/fund", (ClaimsPrincipal user, WorldAllianceService al, AllianceAmountBody body) =>
    AllianceReply(user, al, id => al.FundResearch(id, body.id ?? "", body.coins))).RequireAuthorization();
app.MapPost("/alliance/gift/open", (ClaimsPrincipal user, WorldAllianceService al, AllianceAmountBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var error = al.OpenGift(id, body.id ?? "", out var reward);
    var state = al.State(id);
    state.reward = reward;
    return error == null ? Results.Ok(state) : Results.BadRequest(new { error, state });
}).RequireAuthorization();
app.MapPost("/alliance/boss/start", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, id => al.StartBoss(id))).RequireAuthorization();
app.MapPost("/alliance/boss/report", (ClaimsPrincipal user, WorldAllianceService al, GameDatabase db, AllianceFightBody body) =>
    AllianceReply(user, al, id => Paid(db, id, body, body.won, al.ReportBoss(id, body.damage)))).RequireAuthorization();
app.MapPost("/alliance/expedition/start", (ClaimsPrincipal user, WorldAllianceService al) =>
    AllianceReply(user, al, id => al.StartExpedition(id))).RequireAuthorization();
app.MapPost("/alliance/expedition/report", (ClaimsPrincipal user, WorldAllianceService al, GameDatabase db, AllianceFightBody body) =>
    AllianceReply(user, al, id => Paid(db, id, body, body.won, al.ReportExpedition(id, body.won)))).RequireAuthorization();
app.MapPost("/alliance/lend", (ClaimsPrincipal user, WorldAllianceService al, AllianceAmountBody body) =>
    AllianceReply(user, al, id => al.Lend(id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/alliance/borrow", (ClaimsPrincipal user, WorldAllianceService al, AlliancePlayerBody body) =>
    AllianceReply(user, al, id => al.Borrow(id, body.playerId ?? ""))).RequireAuthorization();
app.MapPost("/alliance/war/start", (ClaimsPrincipal user, WorldAllianceService al, AllianceFightBody body) =>
    AllianceReply(user, al, id => al.StartWarAttack(id, body.id ?? ""))).RequireAuthorization();
app.MapPost("/alliance/war/report", (ClaimsPrincipal user, WorldAllianceService al, GameDatabase db, AllianceFightBody body) =>
    AllianceReply(user, al, id => Paid(db, id, body, body.stars > 0, al.ReportWar(id, body.stars)))).RequireAuthorization();
// an alliance fight the server took: its heroes' XP (why: the report's refusal, then nothing is paid)
static string? Paid(GameDatabase db, string id, AllianceFightBody body, bool won, string? why) { if (why == null) EventFights.HeroXp(db, id, body.heroes, won); return why; }

// Every alliance action answers with the player's new alliance state, or 400 { error, state }.
static IResult AllianceReply(ClaimsPrincipal user, WorldAllianceService al, Func<string, string?> act)
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var error = act(id);
    return error == null ? Results.Ok(al.State(id)) : Results.BadRequest(new { error, state = al.State(id) });
}

// Step 1b — battle sim (1b.7: equip / unique skills from skill-combat.json).
app.MapPost("/battle/simulate", (MeleeSimBody body, HeroCombatData heroData) =>
{
    if (!TryMapUnits(body.left, true, heroData.Catalog, out var left, out var mapErr))
        return Results.BadRequest(new { error = mapErr });
    if (!TryMapUnits(body.right, false, heroData.Catalog, out var right, out mapErr))
        return Results.BadRequest(new { error = mapErr });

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
        Left = left,
        Right = right,
    };
    var res = QuickBattleSim.RunMelee(req.Left, req.Right, req, heroData.Catalog, heroData.Skills);
    return Results.Ok(new
    {
        outcome = res.Outcome.ToString(),
        res.Seed,
        res.Rounds,
        res.LeftAlive,
        res.RightAlive,
        res.RightHp,
        log = res.Log,
        note = "SimBattleRunner; heroId+skills from hero-combat.json / skill-combat.json (1b.6–1b.7)",
    });
}).RequireAuthorization();

app.Run();

static bool TryMapUnits(List<MeleeUnitBody>? list, bool isLeft, HeroCombatCatalog catalog, out List<FightUnit> units, out string? error)
{
    var descs = list?.Select(ToDesc).ToList();
    return MeleeUnitMapper.TryMap(descs, isLeft, catalog, out units, out error);
}

static MeleeUnitDesc ToDesc(MeleeUnitBody u) => new()
{
    Id = u.id,
    HeroId = u.heroId,
    Level = u.level,
    Rarity = u.rarity,
    Column = u.column,
    Hp = u.hp,
    MaxHp = u.maxHp,
    Shield = u.shield,
    Attack = u.attack,
    Defense = u.defense,
    Speed = u.speed,
    Armour = u.armour,
    Intelligence = u.intelligence,
    Luck = u.luck,
    ReflectPercent = u.reflectPercent,
    LifestealPercent = u.lifestealPercent,
    CounterChancePercent = u.counterChancePercent,
    CounterPower = u.counterPower,
    ShareDamagePercent = u.shareDamagePercent,
    UseUnique = u.useUnique ?? true,
    UniqueSkillId = u.uniqueSkillId,
    EquippedSkillIds = u.equippedSkillIds,
};

// resources = true: this server knows Food / Wood / Stone (an older one leaves them out, and the game keeps its own)
/// <summary>A Town action's answer: its refusal (null = done) with the server's progress and wallet, which the game applies.</summary>
/// <summary>A Town action that worked counts towards quests and events (Activity), with the server's own numbers.</summary>
static string? Counted(GameDatabase db, string id, string kind, int amount, string? error)
{
    if (error == null) Activity.Report(db, id, kind, amount);
    return error;
}

static IResult TownReply(string? id, GameDatabase db, Func<string, string?> act)
{
    if (id == null) return Results.Unauthorized();
    var error = act(id);
    if (error == "not_ready") return Results.Conflict(new { error });
    var p = db.GetProgress(id);
    var w = db.GetWallet(id);
    return Results.Ok(new { error, progress = p == null ? null : ProgressJson(p.Value), wallet = w == null ? null : WalletJson(w.Value) });
}

static IResult TradeReply(string? id, GameDatabase db, Func<string, (string? error, int amount)> act)
{
    if (id == null) return Results.Unauthorized();
    var (error, amount) = act(id);
    if (error == "not_ready") return Results.Conflict(new { error });
    var p = db.GetProgress(id);
    var w = db.GetWallet(id);
    return Results.Ok(new { error, amount, progress = p == null ? null : ProgressJson(p.Value), wallet = w == null ? null : WalletJson(w.Value) });
}

static object WalletJson(GameDatabase.WalletRow w) => new { coins = w.Coins, gems = w.Gems, seeded = w.Seeded, food = w.Food, wood = w.Wood, stone = w.Stone, resources = true };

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
    levels = s.Levels.Select(x => new { id = x.Id, level = x.Level }),
    levelsSeeded = s.LevelsSeeded,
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
    profile = p.ProfileJson,
};

static string? FreshProfile(string? json)
{
    try
    {
        if (System.Text.Json.Nodes.JsonNode.Parse(json ?? "") is not System.Text.Json.Nodes.JsonObject o) return null;
        foreach (var k in new[] { "onboarding", "questsTutorial", "townHall3Tutorial" }) o[k] = -1;
        foreach (var k in new[] { "lineup", "loadouts" }) o[k] = "";   // they name heroes and skills the new account doesn't own
        return o.ToJsonString();
    }
    catch (System.Text.Json.JsonException) { return null; }
}

static GameDatabase.ProgressPush ToProgressPush(ProgressPushBody b) =>
    new(b.highestCleared, b.selectedLevel, b.stars, b.buildings, b.research, b.quests, b.profile);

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

/// <summary>What the wallet holds: coins, gems and the Town resources (Docs/TownResources.md).</summary>
static class WalletRules { public static readonly HashSet<string> Kinds = ["coins", "gems", "food", "wood", "stone"]; }
record WalletBootstrap(int coins, int gems, int food = 0, int wood = 0, int stone = 0);
record EventMailClaimBody(string? id);
record WalletChange(string kind, int amount, string? reason);
record HeroIdBody(string heroId);
record SkillIdBody(string skillId);
record SkillShardBody(string skillId, int count);
record SkillLevelsBody(List<GameDatabase.SkillLevelRow>? levels);
record HeroShardBody(string heroId, int count);
record HeroXpBody(string heroId, int amount);
record GachaSummonBody(int pulls, int coinCost, int shrineLevel, string? forcedHero, string? forcedHeroShards, string? forcedSkillShards);
record TownBody(string? id, string? kind, string? action, int amount = 0, int tzMinutes = 0, int hours = 0, List<string>? heroes = null);
record ProgressPushBody(int highestCleared, int selectedLevel, string stars, string buildings, string research, string quests, string? profile = null);
record MeleeSimBody(int seed, int maxRounds, bool decideByHealth, string? targeting, bool keepLog, List<MeleeUnitBody>? left, List<MeleeUnitBody>? right);
record MeleeUnitBody(string id, int column, int hp, int maxHp, int shield, int attack, int defense, int speed, int armour, int intelligence, int luck,
    float reflectPercent, float lifestealPercent, float counterChancePercent, float counterPower, float shareDamagePercent,
    string? heroId, int level, int rarity, bool? useUnique, string? uniqueSkillId, string?[]? equippedSkillIds);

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
record TeleportBody(int x, int y, int index);
record BuildingDefendBody(string buildingId, List<SquadHeroLoadout>? lineup, int power);
record BuildingRemoveBody(string buildingId, int index);
record ShopBuyBody(int index);
/// <summary>No hero = heal every down hero.</summary>
record HealBody(string? hero);
record MarchIdBody(string? marchId);
record MarchOrderBody(string? marchId, string? targetId);
record SignInClaimBody(int day, int tzMinutes);
record CampaignFightBody(int level, string? heroesLoadout);
record ArenaFightBody(string? foe);
record PvpBody(bool ranked, string? heroesLoadout);
record TutorialClaimBody(string? gift, int step, int pulls, List<string>? heroes);
