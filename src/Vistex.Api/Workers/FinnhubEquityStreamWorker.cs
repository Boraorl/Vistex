using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vistex.Application.Market.Catalog;
using Vistex.Application.Market.Dtos;
using Vistex.Application.Market.Interfaces;
using Vistex.Application.Market.Options;
using Vistex.Domain.Enums;
using Vistex.Infrastructure.Market.Providers;
using Vistex.Infrastructure.Options;

namespace Vistex.Api.Workers;

/// <summary>
/// Streams Finnhub trade ticks for US equities into Redis + SignalR (live Forex page).
/// </summary>
public sealed class FinnhubEquityStreamWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<FinnhubOptions> finnhubOptions,
    ILogger<FinnhubEquityStreamWorker> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<string, LiveTick> _ticks = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var apiKey = finnhubOptions.Value.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.LogInformation("Finnhub stream disabled (no API key)");
            return;
        }

        var symbols = AssetCatalog.All
            .Where(a => a.Type == AssetType.Equity)
            .Select(a => FinnhubSymbolMapper.ToFinnhub(a.Symbol))
            .ToList();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunWebSocketSessionAsync(apiKey, symbols, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Finnhub WebSocket session ended; reconnecting in 5s");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task RunWebSocketSessionAsync(
        string apiKey,
        IReadOnlyList<string> finnhubSymbols,
        CancellationToken stoppingToken)
    {
        using var socket = new ClientWebSocket();
        var uri = new Uri($"wss://ws.finnhub.io?token={Uri.EscapeDataString(apiKey)}");
        await socket.ConnectAsync(uri, stoppingToken);
        logger.LogInformation(
            "Finnhub WebSocket connected, subscribing to {Count} symbols",
            finnhubSymbols.Count);

        foreach (var symbol in finnhubSymbols)
        {
            await SendJsonAsync(socket, new { type = "subscribe", symbol }, stoppingToken);
        }

        using var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var flushTimer = new PeriodicTimer(TimeSpan.FromSeconds(1));

        var receiveTask = ReceiveLoopAsync(socket, sessionCts.Token);
        var flushTask = FlushLoopAsync(flushTimer, sessionCts.Token);

        await Task.WhenAny(receiveTask, flushTask);
        sessionCts.Cancel();

        try
        {
            await Task.WhenAll(receiveTask, flushTask);
        }
        catch (OperationCanceledException)
        {
        }

        if (socket.State == WebSocketState.Open)
        {
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "session end", CancellationToken.None);
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var receiveBuffer = new byte[16 * 1024];
        using var messageStream = new MemoryStream();

        while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(receiveBuffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                break;
            }

            messageStream.Write(receiveBuffer, 0, result.Count);
            if (!result.EndOfMessage)
            {
                continue;
            }

            ParseMessage(messageStream.GetBuffer().AsSpan(0, (int)messageStream.Length));
            messageStream.SetLength(0);
        }
    }

    private async Task FlushLoopAsync(PeriodicTimer flushTimer, CancellationToken cancellationToken)
    {
        while (await flushTimer.WaitForNextTickAsync(cancellationToken))
        {
            await FlushLiveQuotesAsync(cancellationToken);
        }
    }

    private void ParseMessage(ReadOnlySpan<byte> utf8Json)
    {
        try
        {
            using var doc = JsonDocument.Parse(utf8Json.ToArray());
            if (!doc.RootElement.TryGetProperty("type", out var typeProp))
            {
                return;
            }

            var type = typeProp.GetString();
            if (type is "ping")
            {
                return;
            }

            if (type != "trade" || !doc.RootElement.TryGetProperty("data", out var data))
            {
                return;
            }

            foreach (var trade in data.EnumerateArray())
            {
                if (!trade.TryGetProperty("s", out var symbolProp)
                    || !trade.TryGetProperty("p", out var priceProp))
                {
                    continue;
                }

                var finnhubSymbol = symbolProp.GetString();
                if (string.IsNullOrWhiteSpace(finnhubSymbol))
                {
                    continue;
                }

                var catalogSymbol = FinnhubSymbolMapper.ToCatalog(finnhubSymbol);
                var price = priceProp.GetDecimal();
                var ts = trade.TryGetProperty("t", out var tProp) && tProp.TryGetInt64(out var ms)
                    ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
                    : DateTimeOffset.UtcNow;

                _ticks[catalogSymbol] = new LiveTick(price, ts);
            }
        }
        catch (JsonException ex)
        {
            logger.LogDebug(ex, "Ignored malformed Finnhub WS payload");
        }
    }

    private async Task FlushLiveQuotesAsync(CancellationToken stoppingToken)
    {
        if (_ticks.IsEmpty)
        {
            return;
        }

        using var scope = scopeFactory.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<IQuoteCache>();
        var notifier = scope.ServiceProvider.GetRequiredService<IMarketQuoteNotifier>();
        var historyRecorder = scope.ServiceProvider.GetRequiredService<IPriceHistoryRecorder>();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<MarketDataOptions>>().Value;

        var cached = (await cache.GetAsync(stoppingToken))?.ToList() ?? [];
        if (cached.Count == 0)
        {
            return;
        }

        var equitySymbols = AssetCatalog.All
            .Where(a => a.Type == AssetType.Equity)
            .Select(a => a.Symbol)
            .ToHashSet(StringComparer.Ordinal);

        var changedQuotes = new List<QuoteDto>();
        for (var i = 0; i < cached.Count; i++)
        {
            var quote = cached[i];
            if (!_ticks.TryGetValue(quote.Symbol, out var tick) || !equitySymbols.Contains(quote.Symbol))
            {
                continue;
            }

            var updated = quote with
            {
                Price = tick.Price,
                QuotedAt = tick.QuotedAt,
                Source = "finnhub:ws"
            };
            cached[i] = updated;
            changedQuotes.Add(updated);
        }

        if (changedQuotes.Count == 0)
        {
            return;
        }

        var ttl = TimeSpan.FromSeconds(Math.Max(120, options.QuoteCacheSeconds));
        await cache.SetAsync(cached, ttl, stoppingToken);
        await notifier.NotifyQuotesUpdatedAsync(cached, stoppingToken);

        // Every flush (1s) upserts the current minute's bucket per symbol — the last tick in a
        // minute naturally becomes that minute's "close", with no extra bookkeeping here.
        await historyRecorder.RecordAsync(changedQuotes, stoppingToken);
    }

    private static async Task SendJsonAsync(
        ClientWebSocket socket,
        object payload,
        CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
    }

    private sealed record LiveTick(decimal Price, DateTimeOffset QuotedAt);
}
