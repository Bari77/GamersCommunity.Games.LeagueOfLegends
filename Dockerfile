# syntax=docker/dockerfile:1
# LeagueOfLegends consumer image. Build context: the repository root.
#   docker build --secret id=github_token,env=GITHUB_TOKEN -t gamerscommunity/leagueoflegends-consumer .
# The token (read:packages) restores GamersCommunity.Core from GitHub Packages; as a secret it never lands in a layer.
# compose.yml passes it as the GITHUB_TOKEN build argument instead, which Podman builds accept everywhere.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG GITHUB_TOKEN=
WORKDIR /src

COPY nuget.config Directory.Build.props stylecop.json .editorconfig ./
COPY LeagueOfLegends.Consumer/LeagueOfLegends.Consumer.csproj LeagueOfLegends.Consumer/
COPY LeagueOfLegends.Database/LeagueOfLegends.Database.csproj LeagueOfLegends.Database/
RUN --mount=type=secret,id=github_token,env=GITHUB_TOKEN_SECRET \
    TOKEN="${GITHUB_TOKEN_SECRET:-$GITHUB_TOKEN}"; \
    if [ -n "$TOKEN" ]; then \
      dotnet nuget update source github --configfile nuget.config \
        --username x-access-token --password "$TOKEN" --store-password-in-clear-text; \
    fi \
    && dotnet restore LeagueOfLegends.Consumer/LeagueOfLegends.Consumer.csproj \
    && rm -f nuget.config

COPY LeagueOfLegends.Consumer/ LeagueOfLegends.Consumer/
COPY LeagueOfLegends.Database/ LeagueOfLegends.Database/
RUN dotnet publish LeagueOfLegends.Consumer/LeagueOfLegends.Consumer.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
ARG VERSION=
LABEL org.opencontainers.image.title="gamerscommunity-leagueoflegends-consumer" org.opencontainers.image.version="${VERSION}"
ENV APP_VERSION="${VERSION}" \
    DOTNET_ENVIRONMENT=Docker
WORKDIR /app
RUN chown app:app /app
COPY --from=build --chown=app:app /app/publish .
USER app
ENTRYPOINT ["dotnet", "LeagueOfLegends.Consumer.dll"]
