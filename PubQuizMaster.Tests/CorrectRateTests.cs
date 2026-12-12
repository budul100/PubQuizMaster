using PubQuizMaster.Core.Extensions;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class CorrectRateTests
    : Base
{
    #region Public Methods

    [Fact]
    public void GetCorrectCounts_RoundWithoutTeams_HasNothingPossible()
    {
        var round = new Round { Length = 10 };

        var (correct, possible) = round.GetCorrectCounts();

        Assert.Equal(0m, correct);
        Assert.Equal(0, possible);
    }

    [Fact]
    public void GetCorrectRate_NoRounds_ReturnsNull()
    {
        Assert.Null(Array.Empty<Round>().GetCorrectRate());
    }

    [Fact]
    public void GetCorrectRate_RoundWithoutTeams_ReturnsNull()
    {
        var round = new Round { Length = 10 };

        Assert.Null(round.GetCorrectRate());
    }

    #endregion Public Methods
}
