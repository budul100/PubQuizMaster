using PubQuizMaster.Core.Extensions;
using PubQuizMasterTests.Commons;
using Xunit;

namespace PubQuizMasterTests;

public class TeamNameComparerTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Compare_Umlaut_SortsLikeBaseLetter()
    {
        var sorted = new[] { "Zebra", "Ärzte", "Anna" }
            .OrderBy(n => n, TeamNameComparer.Instance)
            .ToArray();

        Assert.Equal(["Anna", "Ärzte", "Zebra"], sorted);
    }

    [Fact]
    public void Equals_DifferentCase_ReturnsTrue()
    {
        Assert.True(TeamNameComparer.Instance.Equals("quiz me", "QUIZ ME"));
    }

    #endregion Public Methods
}
