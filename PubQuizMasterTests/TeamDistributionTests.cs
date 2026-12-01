using PubQuizMaster.Core.Extensions;
using PubQuizMasterTests.Commons;
using Xunit;

namespace PubQuizMasterTests;

public class TeamDistributionTests
    : Base
{
    #region Public Methods

    [Fact]
    public void FindStation_AllStationsEmpty_ReturnsFirstStation()
    {
        string[][] stations = [[], []];

        Assert.Equal(0, TeamDistribution.FindStation(stations, "Alpha"));
    }

    [Fact]
    public void FindStation_NameBeyondAllRanges_ReturnsLastStationWithTeams()
    {
        string[][] stations = [["Alpha", "Beta"], ["Gamma"], []];

        Assert.Equal(1, TeamDistribution.FindStation(stations, "Zulu"));
    }

    [Fact]
    public void FindStation_NameInsideRange_ReturnsFirstCoveringStation()
    {
        string[][] stations = [["Alpha", "Beta"], ["Delta", "Echo"]];

        Assert.Equal(0, TeamDistribution.FindStation(stations, "Anna"));
        Assert.Equal(1, TeamDistribution.FindStation(stations, "Charlie"));
    }

    [Fact]
    public void FindStation_NoStations_Throws()
    {
        Assert.Throws<ArgumentException>(() => TeamDistribution.FindStation([], "Alpha"));
    }

    [Fact]
    public void Split_FewerItemsThanStations_LeavesTrailingStationsEmpty()
    {
        var blocks = TeamDistribution.Split(new[] { "A", "B" }, name: n => n, stationCount: 3);

        Assert.Equal([1, 1, 0], blocks.Select(b => b.Length));
    }

    [Fact]
    public void Split_SevenItemsThreeStations_FirstStationsTakeRemainder()
    {
        var items = new[] { "G", "A", "C", "B", "E", "D", "F" };

        var blocks = TeamDistribution.Split(items, name: n => n, stationCount: 3);

        Assert.Equal([3, 2, 2], blocks.Select(b => b.Length));
        Assert.Equal(["A", "B", "C"], blocks[0]);
        Assert.Equal(["D", "E"], blocks[1]);
        Assert.Equal(["F", "G"], blocks[2]);
    }

    [Fact]
    public void Split_ZeroStations_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => TeamDistribution.Split(new[] { "A" }, name: n => n, stationCount: 0));
    }

    #endregion Public Methods
}
