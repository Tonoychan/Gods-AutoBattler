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

app.Run();

static object WalletJson(GameDatabase.WalletRow w) => new { coins = w.Coins, gems = w.Gems, seeded = w.Seeded };

record WalletBootstrap(int coins, int gems);
record WalletChange(string kind, int amount, string? reason);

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
