using Microsoft.EntityFrameworkCore;
using Serilog;
using Vistex.Api;
using Vistex.Api.Endpoints;
using Vistex.Api.Realtime;
using Vistex.Application;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.News.Interfaces;
using Vistex.Infrastructure;
using Vistex.Infrastructure.Options;
using Vistex.Infrastructure.Persistence;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    EnvLoader.LoadRepoDotEnv();
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext()
            .WriteTo.Console());

    builder.Services.AddApplication();

    if (builder.Environment.IsEnvironment("Testing"))
    {
        builder.Services.AddApplicationTestingStubs();
        builder.Services.AddHealthChecks();
    }
    else
    {
        builder.Services.AddInfrastructure(builder.Configuration);
        builder.Services.AddHostedService<Vistex.Api.Workers.MarketDataRefreshWorker>();
        builder.Services.AddHostedService<Vistex.Api.Workers.FinnhubEquityStreamWorker>();
        builder.Services.AddHostedService<Vistex.Api.Workers.NewsRefreshWorker>();
        builder.Services.AddHostedService<Vistex.Api.Workers.NewsSymbolEnrichmentWorker>();
        builder.Services.AddHostedService<Vistex.Api.Workers.PriceHistoryRetentionWorker>();

        var postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
        var redisConnectionString = builder.Configuration
            .GetSection(RedisOptions.SectionName)
            .Get<RedisOptions>()?.ConnectionString ?? "localhost:6379";

        builder.Services.AddHealthChecks()
            .AddNpgSql(postgresConnectionString!, name: "postgres")
            .AddRedis(redisConnectionString, name: "redis");
    }

    builder.Services.AddSignalR();
    builder.Services.AddSingleton<IMarketQuoteNotifier, SignalRMarketQuoteNotifier>();
    builder.Services.AddSingleton<INewsUpdateNotifier, SignalRNewsUpdateNotifier>();

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Frontend", policy =>
            policy.WithOrigins(
                    "http://localhost:3000",
                    "http://127.0.0.1:3000")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials());
    });

    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    var app = builder.Build();

    if (!app.Environment.IsEnvironment("Testing"))
    {
        // Apply pending EF migrations on boot so `docker compose up` (and a fresh
        // local Postgres) come up without a separate `dotnet ef database update` step.
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VistexDbContext>();
        await db.Database.MigrateAsync();
        Log.Information("Database migrations applied");
    }

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseCors("Frontend");

    app.MapHealthChecks("/health");
    app.MapMarketEndpoints();
    app.MapAssetEndpoints();
    app.MapNewsEndpoints();
    app.MapPortfolioEndpoints();
    app.MapCalendarEndpoints();
    app.MapHub<MarketHub>("/hubs/market");

    app.MapGet("/", () => Results.Redirect("/swagger"))
        .ExcludeFromDescription();

    Log.Information("Starting Vistex API");
    await app.RunAsync();
}
catch (Exception ex) when (ex is not Microsoft.Extensions.Hosting.HostAbortedException)
{
    // HostAbortedException is intentionally thrown by tooling that only needs the built host
    // (WebApplicationFactory in integration tests, `dotnet ef` design-time services) — letting
    // it propagate is what makes those work; swallowing it here would break both.
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program;
