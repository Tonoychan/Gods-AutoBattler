# Hosting world-server (step 5.2)

## Minimal production shape
1. **PostgreSQL** managed database (Neon, Supabase, Railway Postgres, etc.) or a VM running Postgres.
2. **world-server** container or `dotnet WorldServer.dll` behind **HTTPS** (Caddy, nginx, or the host’s load balancer).
3. Unity **WorldServerSettings** `baseUrl` = your public `https://api.example.com` (no trailing slash).

## Environment variables
| Variable | Example |
|----------|---------|
| `Database__Provider` | `Postgres` |
| `ConnectionStrings__Game` | `Host=…;Database=…;Username=…;Password=…` |
| `Urls` | `http://+:8080` (reverse proxy terminates TLS; `ASPNETCORE_URLS` loses to appsettings.json) |
| `Gacha__BlueprintPath` | `/server/blueprint.json` (Docker image includes `/server`) |
| `HeroCombat__DataPath` | `/server/hero-combat.json` |

JWT validation uses `appsettings.json` **Ugs** section (Unity project id + JWKS). Keep that file on the server; do not commit secrets beyond what is already in the repo.

## Reverse proxy (Caddy example)
```
api.example.com {
    reverse_proxy localhost:5080
}
```

Enable forwarded headers: the app uses `X-Forwarded-Proto` so generated links stay on HTTPS.

## Migrate from local SQLite
On a machine that can reach both the old `data/game.db` and the new Postgres:

```powershell
cd world-server
$env:ConnectionStrings__Game="Host=…;…"
dotnet run -- migrate-sqlite-to-postgres
```

Players keep the same UGS `sub` ids; Unity does not need a reinstall.