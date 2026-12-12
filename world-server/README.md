# World Map server

The authoritative server for the shared World Map (Docs/WorldMap.md, step 3+). Runs on this PC for now; hosting is
picked at step 5.

## Run
Needs the .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`).

    cd world-server
    dotnet run

It listens on http://localhost:5080 (`appsettings.json`).

## Sign-in
Every endpoint except `/health` needs the player's UGS access token (`Authorization: Bearer <token>`). The server
checks it against Unity's public keys (JWKS), the issuer and the audience `upid:<project id>`, and reads the player
id from `sub`. In the game, `WorldServer.Me()` (Assets/Scripts/Account/WorldServer.cs) makes that call.

## Endpoints
- `GET /health`: is it up.
- `GET /me`: the player id the server read from your token.
