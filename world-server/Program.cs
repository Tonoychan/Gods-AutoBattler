// World Map server (step 3 skeleton). Runs on this PC for now (user decision 2026-12-13); hosting is picked at step 5.
// Every request but /health must carry the player's UGS access token: "Authorization: Bearer <token>".
using System.Security.Claims;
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

app.MapPost("/heroes/star-up", (ClaimsPrincipal user, GameDatabase db, HeroIdBody body) =>
{
    string? id = PlayerId(user);
    if (id == null) return Results.Unauthorized();
    var (ok, snap) = db.StarUp(id, body.heroId);
    return ok
        ? Results.Ok(HeroesJson(snap!.Value))
        : Results.Conflict(new { error = "cannot_star_up", heroes = snap == null ? null : HeroesJson(snap.Value) });
}).RequireAuthorization();

app.Run();

static object WalletJson(GameDatabase.WalletRow w) => new { coins = w.Coins, gems = w.Gems, seeded = w.Seeded };

static object HeroesJson(GameDatabase.HeroesSnapshot h) => new
{
    seeded = h.Seeded,
    owned = h.Owned,
    shards = h.Shards.Select(s => new { id = s.Id, count = s.Count }),
    progress = h.Progress.Select(p => new { hero = p.Hero, level = p.Level, xp = p.Xp, rarity = p.Rarity }),
};

record WalletBootstrap(int coins, int gems);
record WalletChange(string kind, int amount, string? reason);
record HeroIdBody(string heroId);
record HeroShardBody(string heroId, int count);
record HeroXpBody(string heroId, int amount);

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
