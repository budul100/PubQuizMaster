using PubQuizMaster.Core.Extensions;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class CompetitionRankingTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Rank_EmptyInput_ReturnsEmpty()
    {
        var result = Array.Empty<int>().Rank(score: s => s);

        Assert.Empty(result);
    }

    [Fact]
    public void Rank_EqualScores_KeepInputOrder()
    {
        var items = new[] { ("B", 10m), ("A", 10m) };

        var result = items.Rank(score: i => i.Item2);

        Assert.Equal(["B", "A"], result.Select(r => r.Item.Item1));
    }

    [Fact]
    public void Rank_EqualScores_ShareRankAndSkipNext()
    {
        var items = new[] { ("A", 10m), ("B", 10m), ("C", 5m) };

        var result = items.Rank(score: i => i.Item2);

        Assert.Equal([1, 1, 3], result.Select(r => r.Rank));
    }

    [Fact]
    public void Rank_NonCompetitiveItem_DoesNotPushRegularItemsDown()
    {
        var items = new[] { ("Guest", 20m, true), ("A", 10m, false) };

        var result = items.Rank(
            score: i => i.Item2,
            isNonCompetitive: i => i.Item3);

        Assert.Equal(1, result.Single(r => r.Item.Item1 == "A").Rank);
    }

    [Fact]
    public void Rank_NonCompetitiveItem_GetsRankOfRegularItemWithSameScoreAndSortsBehindIt()
    {
        var items = new[] { ("A", 10m, false), ("B", 10m, true), ("C", 5m, false) };

        var result = items.Rank(
            score: i => i.Item2,
            isNonCompetitive: i => i.Item3);

        Assert.Equal(["A", "B", "C"], result.Select(r => r.Item.Item1));
        Assert.Equal([1, 1, 2], result.Select(r => r.Rank));
    }

    #endregion Public Methods
}
