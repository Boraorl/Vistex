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

    [Fact]
    public void Compute_MergesGdpHeadlineVariants_AboveDefaultThreshold()
    {
        var score = TitleSimilarity.Compute(
            "US economic growth slows to 1.5% in second quarter",
            "US economic growth slows in second quarter, but domestic demand robust");

        Assert.True(score >= 0.6, $"Expected GDP variants to merge, got {score}");
    }

    [Fact]
    public void Compute_MergesTurkishBoEVariants_AboveDefaultThreshold()
    {
        var score = TitleSimilarity.Compute(
            "İngiltere Merkez Bankası faizi sabit tuttu: Politika faizi yüzde 3,75'te",
            "İngiltere Merkez Bankası, politika faizini yüzde 3,75'te sabit bıraktı");

        Assert.True(score >= 0.6, $"Expected TR BoE variants to merge, got {score}");
    }
}
