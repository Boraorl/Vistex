using Microsoft.Extensions.Logging.Abstractions;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Services;

namespace Vistex.UnitTests.Market;

public class QuoteServiceTests
{
    [Fact]
    public async Task GetLatestQuotesAsync_ReturnsCachedQuotes_WhenCacheHit()
    {
        var cached = new List<QuoteDto>
        {
            new("USDTRY", "US Dollar / Turkish Lira", "Forex", 47.1m, "TRY", null, null, "frankfurter:TCMB", DateTimeOffset.UtcNow)
        };

        var cache = new FakeQuoteCache(cached);
        var reader = new FakeLatestQuoteReader([]);
        var service = new QuoteService(cache, reader, NullLogger<QuoteService>.Instance);

        var quotes = await service.GetLatestQuotesAsync();

        Assert.Single(quotes);
        Assert.Equal("USDTRY", quotes[0].Symbol);
        Assert.Equal("TRY", quotes[0].QuoteCurrency);
    }

    [Fact]
    public async Task GetLatestQuotesAsync_FallsBackToStore_WhenCacheMiss()
    {
        var stored = new List<QuoteDto>
        {
            new("BTCUSD", "Bitcoin", "Crypto", 65000m, "USD", null, null, "coingecko", DateTimeOffset.UtcNow)
        };

        var cache = new FakeQuoteCache(null);
        var reader = new FakeLatestQuoteReader(stored);
        var service = new QuoteService(cache, reader, NullLogger<QuoteService>.Instance);

        var quotes = await service.GetLatestQuotesAsync();

        Assert.Single(quotes);
        Assert.Equal("BTCUSD", quotes[0].Symbol);
        Assert.Equal("USD", quotes[0].QuoteCurrency);
    }

    private sealed class FakeQuoteCache(IReadOnlyList<QuoteDto>? quotes) : IQuoteCache
    {
        public Task<IReadOnlyList<QuoteDto>?> GetAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(quotes);

        public Task SetAsync(
            IReadOnlyList<QuoteDto> quotesToSet,
            TimeSpan timeToLive,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeLatestQuoteReader(IReadOnlyList<QuoteDto> quotes) : ILatestQuoteReader
    {
        public Task<IReadOnlyList<QuoteDto>> GetLatestAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(quotes);
    }
}
