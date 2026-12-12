using System.Globalization;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class CultureTests
    : Base
{
    [Fact]
    public void Compare_GermanUmlaut_FollowsIcuCollation()
    {
        // Team names are sorted with German collation, this fails when ICU is missing (invariant globalization)
        var culture = CultureInfo.GetCultureInfo("de-DE");

        var result = string.Compare("Ärzte", "Zebra", culture, CompareOptions.None);

        Assert.True(result < 0);
    }
}
