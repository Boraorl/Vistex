using Vistex.Application.News.Deduplication;

namespace Vistex.UnitTests.News;

public class TitleSimilarityTests
{
    [Fact]
    public void Compute_ReturnsHighScore_ForSameStoryDifferentWording()
    {
        var score = TitleSimilarity.Compute(
            "Fed Holds Interest Rates Steady Amid Inflation Concerns",
            "Federal Reserve Holds Rates Steady on Inflation Worries");

        Assert.True(score >= 0.4, $"Expected reasonably high similarity, got {score}");
    }

    [Fact]
    public void Compute_ReturnsLowScore_ForUnrelatedStories()
    {
        var score = TitleSimilarity.Compute(
            "Gold Prices Slip as Dollar Strengthens",
            "SpaceX Launches New Satellite Batch");

        Assert.True(score < 0.2, $"Expected low similarity, got {score}");
    }

    [Fact]
    public void Compute_ReturnsZero_ForEmptyTitle()
    {
        var score = TitleSimilarity.Compute("", "Some real headline");

        Assert.Equal(0, score);
    }
}
