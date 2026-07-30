using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Extensions.Http;
using StackExchange.Redis;
using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Calendar.Options;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Options;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Options;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Infrastructure.Calendar;
using Vistex.Infrastructure.Market;
using Vistex.Infrastructure.Market.Providers;
using Vistex.Infrastructure.News;
using Vistex.Infrastructure.Options;
using Vistex.Infrastructure.Persistence;
using Vistex.Infrastructure.Portfolio;

namespace Vistex.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.Configure<RedisOptions>(configuration.GetSection(RedisOptions.SectionName));
        services.Configure<MarketDataOptions>(configuration.GetSection(MarketDataOptions.SectionName));
        services.Configure<FinnhubOptions>(configuration.GetSection(FinnhubOptions.SectionName));
        services.Configure<CoinGeckoOptions>(configuration.GetSection(CoinGeckoOptions.SectionName));
        services.Configure<TwelveDataOptions>(configuration.GetSection(TwelveDataOptions.SectionName));
        services.PostConfigure<TwelveDataOptions>(o =>
        {
            // Accept legacy TWELVE_DATA__APIKEY from older .env files.
            if (string.IsNullOrWhiteSpace(o.ApiKey))
            {
                o.ApiKey = Environment.GetEnvironmentVariable("TWELVE_DATA__APIKEY")
                    ?? Environment.GetEnvironmentVariable("TwelveData__ApiKey")
                    ?? string.Empty;
            }

            o.ApplyComputedIntervals(
                TwelveDataSymbolMaps.ForexFromCatalog().Count,
                TwelveDataSymbolMaps.BistFromCatalog().Count,
                TwelveDataSymbolMaps.Commodities.Length);
        });
        services.Configure<NewsOptions>(configuration.GetSection(NewsOptions.SectionName));
        services.Configure<CalendarOptions>(configuration.GetSection(CalendarOptions.SectionName));

        var finnhubKey = configuration.GetSection(FinnhubOptions.SectionName).Get<FinnhubOptions>()?.ApiKey
            ?? Environment.GetEnvironmentVariable("FINNHUB__APIKEY")
            ?? Environment.GetEnvironmentVariable("Finnhub__ApiKey");
        if (string.IsNullOrWhiteSpace(finnhubKey))
        {
            throw new InvalidOperationException(
                "Finnhub:ApiKey is required (US equities). Set Finnhub__ApiKey in .env.");
        }

        var twelveKey = configuration.GetSection(TwelveDataOptions.SectionName).Get<TwelveDataOptions>()?.ApiKey
            ?? Environment.GetEnvironmentVariable("TWELVE_DATA__APIKEY")
            ?? Environment.GetEnvironmentVariable("TwelveData__ApiKey");
        if (string.IsNullOrWhiteSpace(twelveKey))
        {
            throw new InvalidOperationException(
                "TwelveData:ApiKey is required (currencies, commodities, BIST). Set TwelveData__ApiKey in .env.");
        }

        // Ensure options object used by DI has the resolved key even if env alias was used.
        services.PostConfigure<FinnhubOptions>(o =>
        {
            if (string.IsNullOrWhiteSpace(o.ApiKey))
            {
                o.ApiKey = finnhubKey;
            }
        });
        services.PostConfigure<TwelveDataOptions>(o =>
        {
            if (string.IsNullOrWhiteSpace(o.ApiKey))
            {
                o.ApiKey = twelveKey;
            }
        });
        services.PostConfigure<CoinGeckoOptions>(o =>
        {
            if (string.IsNullOrWhiteSpace(o.ApiKey))
            {
                o.ApiKey = Environment.GetEnvironmentVariable("COINGECKO__APIKEY")
                    ?? Environment.GetEnvironmentVariable("CoinGecko__ApiKey")
                    ?? string.Empty;
            }
        });

        var postgresConnectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("Connection string 'Postgres' is not configured.");

        services.AddDbContext<VistexDbContext>(options =>
            options.UseNpgsql(postgresConnectionString));

        var redisConnectionString = configuration.GetSection(RedisOptions.SectionName)
            .Get<RedisOptions>()?.ConnectionString
            ?? "localhost:6379";

        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redisConnectionString);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });

        services.AddScoped<IAssetSyncService, AssetSyncService>();
        services.AddScoped<IPriceQuoteWriter, PriceQuoteWriter>();
        services.AddScoped<ILatestQuoteReader, LatestQuoteReader>();
        services.AddSingleton<IQuoteCache, RedisQuoteCache>();
        services.AddScoped<IPriceHistoryStore, PriceHistoryStore>();
        services.AddSingleton<IChartCache, RedisChartCache>();

        services.AddHttpClient<CoinGeckoCryptoProvider>(client =>
            {
                client.BaseAddress = new Uri("https://api.coingecko.com/");
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Vistex/1.0");
            })
            .AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<CoinGeckoChartProvider>(client =>
            {
                client.BaseAddress = new Uri("https://api.coingecko.com/");
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Vistex/1.0");
            })
            .AddPolicyHandler(GetRetryPolicy());
        services.AddTransient<ICryptoChartProvider>(sp => sp.GetRequiredService<CoinGeckoChartProvider>());

        services.AddHttpClient<FinnhubProfileProvider>(client =>
            {
                client.BaseAddress = new Uri("https://finnhub.io/");
                client.Timeout = TimeSpan.FromSeconds(15);
            })
            .AddPolicyHandler(GetRetryPolicy());
        services.AddTransient<IAssetProfileProvider>(sp => sp.GetRequiredService<FinnhubProfileProvider>());

        services.AddHttpClient<ForexFactoryCalendarProvider>(client =>
            {
                client.BaseAddress = new Uri("https://nfs.faireconomy.media/");
                client.Timeout = TimeSpan.FromSeconds(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Vistex/1.0");
            })
            .AddPolicyHandler(GetRetryPolicy());
        services.AddTransient<IEconomicCalendarProvider>(sp => sp.GetRequiredService<ForexFactoryCalendarProvider>());

        services.Configure<YouTubeOptions>(configuration.GetSection(YouTubeOptions.SectionName));
        services.AddHttpClient<CalendarLiveStreamResolver>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "Mozilla/5.0 (compatible; Vistex/1.0; +https://github.com/Boraorl/Vistex)");
            })
            .AddPolicyHandler(GetRetryPolicy());
        services.AddTransient<ICalendarLiveStreamResolver>(sp =>
            sp.GetRequiredService<CalendarLiveStreamResolver>());

        services.AddHttpClient<FinnhubEquityProvider>(client =>
            {
                client.BaseAddress = new Uri("https://finnhub.io/");
                client.Timeout = TimeSpan.FromSeconds(20);
            })
            .AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<YahooHistoryChartProvider>(client =>
            {
                client.BaseAddress = new Uri("https://query1.finance.yahoo.com/");
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "Mozilla/5.0 (compatible; Vistex/1.0; +https://github.com/Boraorl/Vistex)");
            })
            .AddPolicyHandler(GetRetryPolicy());
        services.AddTransient<IMarketHistoryChartProvider>(sp => sp.GetRequiredService<YahooHistoryChartProvider>());

        services.AddHttpClient<TwelveDataForexProvider>(client =>
            {
                client.BaseAddress = new Uri("https://api.twelvedata.com/");
                client.Timeout = TimeSpan.FromSeconds(60);
            })
            .AddPolicyHandler(GetTwelveDataRetryPolicy());

        services.AddHttpClient<TwelveDataCommodityProvider>(client =>
            {
                client.BaseAddress = new Uri("https://api.twelvedata.com/");
                client.Timeout = TimeSpan.FromSeconds(60);
            })
            .AddPolicyHandler(GetTwelveDataRetryPolicy());

        services.AddHttpClient<TwelveDataBistProvider>(client =>
            {
                client.BaseAddress = new Uri("https://api.twelvedata.com/");
                client.Timeout = TimeSpan.FromSeconds(60);
            })
            .AddPolicyHandler(GetTwelveDataRetryPolicy());

        services.AddTransient<IMarketPriceProvider>(sp => sp.GetRequiredService<CoinGeckoCryptoProvider>());
        services.AddTransient<IMarketPriceProvider>(sp => sp.GetRequiredService<FinnhubEquityProvider>());
        services.AddTransient<IMarketPriceProvider>(sp => sp.GetRequiredService<TwelveDataForexProvider>());
        services.AddTransient<IMarketPriceProvider>(sp => sp.GetRequiredService<TwelveDataCommodityProvider>());
        services.AddTransient<IMarketPriceProvider>(sp => sp.GetRequiredService<TwelveDataBistProvider>());

        services.AddScoped<INewsArticleStore, NewsArticleStore>();
        services.AddScoped<INewsReader, NewsReader>();
        services.AddScoped<INewsSymbolCatalog, NewsSymbolCatalog>();
        services.AddScoped<INewsSymbolExtractor, NewsSymbolExtractor>();
        services.AddScoped<INewsSymbolEnrichmentService, NewsSymbolEnrichmentService>();
        services.AddScoped<INewsProviderHealthStore, NewsProviderHealthStore>();

        services.AddHttpClient<RssNewsProvider>(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(20);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Vistex/1.0)");
            })
            .AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<ArticleContentFetcher>(client =>
            {
                // Prefer RSS summary over a slow article scrape.
                client.Timeout = TimeSpan.FromSeconds(4);
                // Browser-like UA — some publishers 403 bot UAs.
                client.DefaultRequestHeaders.UserAgent.ParseAdd(
                    "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            });

        services.AddTransient<INewsSourceProvider>(sp => sp.GetRequiredService<RssNewsProvider>());
        services.AddTransient<IArticleContentFetcher>(sp => sp.GetRequiredService<ArticleContentFetcher>());

        services.AddScoped<IPortfolioTransactionStore, PortfolioTransactionStore>();

        return services;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetTwelveDataRetryPolicy()
    {
        // No auto-retry on 429 — the shared rate gate already backs off.
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .WaitAndRetryAsync(1, _ => TimeSpan.FromSeconds(5));
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(response => (int)response.StatusCode == 429)
            .WaitAndRetryAsync(3, attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt)));
    }
}
