using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Vistex.IntegrationTests;

/// <summary>
/// Guards against a class of startup bug: any endpoint parameter typed as an
/// interface that's only registered by <c>AddInfrastructure</c> (not by the
/// "Testing" stubs) makes minimal API's route/body inference throw during
/// endpoint-data-source initialization — which surfaces everywhere as an
/// unrelated-looking <c>ObjectDisposedException: IServiceProvider</c> from
/// <see cref="WebApplicationFactory{TEntryPoint}"/>, not as the real error.
/// </summary>
public class ChartAndProfileEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public ChartAndProfileEndpointTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
        }).CreateClient();
    }

    [Fact]
    public async Task GetChart_ReturnsNotFound_WhenNoLocalHistoryCacheOrProviderIsAvailable()
    {
        var response = await _client.GetAsync("/api/v1/market/quotes/BTCUSD/chart?days=7");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetProfile_ReturnsNotFound_WhenNoProviderIsConfigured()
    {
        var response = await _client.GetAsync("/api/v1/market/quotes/AAPL/profile");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetCalendarEvents_ReturnsOk_WithEmptyDataset()
    {
        var response = await _client.GetAsync("/api/v1/calendar/events");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"data\"", content);
    }

    [Fact]
    public async Task GetRelatedCalendar_ReturnsOk_WithEmptyDataset()
    {
        var response = await _client.GetAsync("/api/v1/calendar/related/BTCUSD");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"data\"", content);
    }

    [Fact]
    public async Task GetAssetIntelligence_ReturnsOk_ForKnownSymbol()
    {
        var response = await _client.GetAsync("/api/v1/assets/BTCUSD/intelligence");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"symbol\"", content);
        Assert.Contains("\"market\"", content);
    }
}
