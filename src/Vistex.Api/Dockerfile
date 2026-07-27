FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY Vistex.sln ./
COPY src/Vistex.Domain/Vistex.Domain.csproj src/Vistex.Domain/
COPY src/Vistex.Application/Vistex.Application.csproj src/Vistex.Application/
COPY src/Vistex.Infrastructure/Vistex.Infrastructure.csproj src/Vistex.Infrastructure/
COPY src/Vistex.Api/Vistex.Api.csproj src/Vistex.Api/

RUN dotnet restore src/Vistex.Api/Vistex.Api.csproj

COPY src/Vistex.Domain/ src/Vistex.Domain/
COPY src/Vistex.Application/ src/Vistex.Application/
COPY src/Vistex.Infrastructure/ src/Vistex.Infrastructure/
COPY src/Vistex.Api/ src/Vistex.Api/

RUN dotnet publish src/Vistex.Api/Vistex.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:5080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .

EXPOSE 5080

HEALTHCHECK --interval=15s --timeout=5s --start-period=45s --retries=5 \
  CMD curl -fsS http://127.0.0.1:5080/health || exit 1

USER app

ENTRYPOINT ["dotnet", "Vistex.Api.dll"]
