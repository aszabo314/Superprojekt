# ── Build ─────────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build

# The native WASM link runs emscripten, which needs python.
RUN apt-get update && apt-get install -y --no-install-recommends python3 && rm -rf /var/lib/apt/lists/*
RUN dotnet workload install wasm-tools

WORKDIR /src
COPY . .
RUN dotnet tool restore
RUN dotnet paket restore

# The server project references the client, so this publishes both: the WASM
# client lands in /app/wwwroot and the server hosts it next to the API.
RUN dotnet publish src/Superserver/Superserver.fsproj -c Release -o /app

# ── Runtime ───────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
# Save files and exported logs go to `data` under the content root (/app).
COPY --from=build /src/src/Superserver/data ./data

EXPOSE 8080
ENTRYPOINT ["dotnet", "Superserver.dll"]
