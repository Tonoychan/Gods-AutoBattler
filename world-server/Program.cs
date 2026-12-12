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

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { ok = true, time = DateTime.UtcNow }));

// Who the server thinks you are: the first call the game makes after signing in.
app.MapGet("/me", (ClaimsPrincipal user) => Results.Ok(new { playerId = user.FindFirst("sub")?.Value }))
   .RequireAuthorization();

app.Run();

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
