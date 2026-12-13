# Runs on .NET 10: .NET 8 went out of support on 10 November 2026, and upstream's
# images moved to .NET 10 then. The embedded agent's project targets net10.0 (a
# fork edit: restore ignores -f, so the project file has to name it). The
# libraries multi-target up to net10.0, and restoring them needs SDK 10.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish examples/MTConnect.NET-Agent-Embedded/MTConnect.NET-Agent-Embedded.csproj \
    -c Release -f net10.0 -r linux-x64 --self-contained false \
    -o /app/publish

# Alpine 3.25, named explicitly: in Dec 2026 the floating 10.0-alpine tag was still Alpine 3.24,
# whose repo lacks the busybox (CVE-2026-140044) and musl (CVE-2026-107891) fixes. Move to the
# next alpineX.Y tag when Microsoft publishes it.
FROM mcr.microsoft.com/dotnet/runtime:10.0-alpine3.25 AS runtime
# apk upgrade: take Alpine's latest security fixes (e.g. zlib, musl) at build time instead of
# waiting for Microsoft to refresh the base image. Stays within the base image's Alpine release.
RUN apk upgrade --no-cache && apk add --no-cache icu-libs
ENV DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false
WORKDIR /app
COPY --from=build /app/publish .
# Run as the base image's non-root "app" user (UID 1654), not root. The program files stay
# root-owned; the agent writes agent.information.json and buffer/ in /app, plus logs/ and state/.
# Bind-mounted logs/ and state/ must be writable by UID 1654 (on a Linux host:
#   sudo chown -R 1654:1654 logs state).
RUN mkdir -p /app/buffer /app/logs /app/state \
    && chown $APP_UID:$APP_UID /app /app/buffer /app/logs /app/state
# Health check: requests /probe from the http-server module (port 5000 unless
# MTCONNECT_HEALTHCHECK_PORT is set), so "docker ps" shows unhealthy if the agent stops answering.
# The script came from upstream's release builder, which upstream has since removed.
COPY --from=build --chmod=755 /src/deploy/docker-healthcheck.sh /usr/local/bin/
USER $APP_UID
EXPOSE 5000
HEALTHCHECK --interval=30s --timeout=10s --start-period=60s --retries=3 CMD ["/usr/local/bin/docker-healthcheck.sh"]
ENTRYPOINT ["dotnet", "MTConnect.NET-Agent-Embedded.dll"]
