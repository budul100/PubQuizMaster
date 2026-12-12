using PubQuizMaster.Services.Standings;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class MatchingServiceTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Normalize_BlankInput_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, MatchingService.Normalize("   "));
    }

    [Fact]
    public void Normalize_MultipleSpaces_AreCollapsed()
    {
        Assert.Equal("a b", MatchingService.Normalize("a    b"));
    }

    [Fact]
    public void Normalize_PunctuationAndCase_AreRemoved()
    {
        Assert.Equal("quiz me baby", MatchingService.Normalize("  Quiz, Me! Baby  "));
    }

    [Fact]
    public void Normalize_Umlauts_AreKept()
    {
        Assert.Equal("äpfel birnen", MatchingService.Normalize("Äpfel & Birnen"));
    }

    #endregion Public Methods
}
