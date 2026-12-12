using PubQuizMaster.Core.Helpers;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class LocalClockTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Today_Always_IsWithinOneDayOfUtc()
    {
        var utc = DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;

        Assert.InRange(
            actual: LocalClock.Today.DayNumber,
            low: utc - 1,
            high: utc + 1);
    }

    #endregion Public Methods
}
