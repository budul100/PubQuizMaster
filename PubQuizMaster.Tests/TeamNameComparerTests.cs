using PubQuizMaster.Core.Extensions;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class TeamNameComparerTests
    : Base
{
    #region Private Fields

    private static readonly string[] sourceArray = ["Zebra", "Ärzte", "Anna"];

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public void Compare_Umlaut_SortsLikeBaseLetter()
    {
        var sorted = sourceArray.OrderBy(n => n, TeamNameComparer.Instance)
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
