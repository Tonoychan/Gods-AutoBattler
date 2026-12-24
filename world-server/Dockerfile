FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY battle-sim/ battle-sim/
COPY world-server/ world-server/
# blueprint, hero-combat, skill-combat (without it every fight runs with no skills, silently), myth-quiz
COPY server/*.json server/
RUN dotnet publish world-server/WorldServer.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=build /src/server /server
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "WorldServer.dll"]