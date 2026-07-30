using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Vistex.Application.Calendar.Interfaces;
using Vistex.Application.Calendar.Options;
using Vistex.Application.Calendar.Rules;
using Vistex.Application.Calendar.Services;
using Vistex.Application.Common;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Options;
using Vistex.Application.Market.Services;
using Vistex.Application.News.Interfaces;
using Vistex.Application.News.Options;
using Vistex.Application.News.Services;
using Vistex.Application.Portfolio.Interfaces;
using Vistex.Application.Portfolio.Services;

namespace Vistex.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddOptions<MarketDataOptions>();
        services.AddOptions<NewsOptions>();
        services.AddOptions<CalendarOptions>();

        services.TryAddSingleton<IMarketQuoteNotifier, NullMarketQuoteNotifier>();
        services.TryAddSingleton<INewsUpdateNotifier, NullNewsUpdateNotifier>();

        services.AddScoped<IQuoteService, QuoteService>();
        services.AddScoped<IMarketDataIngestionService, MarketDataIngestionService>();
        services.AddScoped<IPriceHistoryRecorder, PriceHistoryRecorder>();
        services.AddScoped<IChartService, ChartService>();
        services.AddSingleton<IMarketScheduleService, MarketScheduleService>();
        services.AddScoped<IAssetIntelligenceService, AssetIntelligenceService>();

        services.AddScoped<INewsService, NewsService>();
        services.AddScoped<INewsIngestionService, NewsIngestionService>();

        services.AddScoped<IPortfolioService, PortfolioService>();
        services.AddScoped<IPortfolioPerformanceService, PortfolioPerformanceService>();
        services.AddScoped<IPortfolioBookCalendarService, PortfolioBookCalendarService>();

        RegisterCalendarRelevanceRules(services);
        services.AddSingleton<RelevanceScoringEngine>();
        services.AddScoped<IRelatedCalendarEngine, RelatedCalendarEngine>();

        return services;
    }

    private static void RegisterCalendarRelevanceRules(IServiceCollection services)
    {
        services.AddSingleton<ICalendarRelevanceRule, CurrencyMatchRule>();
        services.AddSingleton<ICalendarRelevanceRule, FedRule>();
        services.AddSingleton<ICalendarRelevanceRule, InflationRule>();
        services.AddSingleton<ICalendarRelevanceRule, EmploymentRule>();
        services.AddSingleton<ICalendarRelevanceRule, CentralBankRule>();
        services.AddSingleton<ICalendarRelevanceRule, OilRule>();
        services.AddSingleton<ICalendarRelevanceRule, CryptoRule>();
        services.AddSingleton<ICalendarRelevanceRule, GdpRule>();
        services.AddSingleton<ICalendarRelevanceRule, HighImpactRule>();
        services.AddSingleton<ICalendarRelevanceRule, Upcoming24HoursRule>();
        services.AddSingleton<ICalendarRelevanceRule, AffectedSymbolRule>();
    }

    public static IServiceCollection AddApplicationTestingStubs(this IServiceCollection services)
    {
        services.TryAddSingleton<IQuoteCache, NullQuoteCache>();
        services.TryAddSingleton<ILatestQuoteReader, EmptyLatestQuoteReader>();
        services.TryAddSingleton<IChartCache, NullChartCache>();
        services.TryAddSingleton<ICryptoChartProvider, NullCryptoChartProvider>();
        services.TryAddSingleton<IMarketHistoryChartProvider, NullMarketHistoryChartProvider>();
        services.TryAddSingleton<IPriceHistoryStore, NullPriceHistoryStore>();
        services.TryAddSingleton<IAssetProfileProvider, NullAssetProfileProvider>();
        services.TryAddSingleton<IEconomicCalendarProvider, NullEconomicCalendarProvider>();
        services.TryAddSingleton<INewsReader, NullNewsReader>();
        services.TryAddSingleton<IPortfolioTransactionStore, NullPortfolioTransactionStore>();
        services.TryAddSingleton<IAssetSyncService, NullAssetSyncService>();
        return services;
    }
}
