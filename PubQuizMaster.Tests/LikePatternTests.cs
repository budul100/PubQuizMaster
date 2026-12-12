using PubQuizMaster.Services.Common;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class LikePatternTests
    : Base
{
    #region Public Methods

    [Theory]
    [InlineData("quiz", "%quiz%")]
    [InlineData("100%", "%100\\%%")]
    [InlineData("a_b", "%a\\_b%")]
    [InlineData("a\\b", "%a\\\\b%")]
    public void Contains_SpecialCharacters_AreEscaped(string value, string expected)
    {
        Assert.Equal(
            expected: expected,
            actual: LikePattern.Contains(value));
    }

    #endregion Public Methods
}
