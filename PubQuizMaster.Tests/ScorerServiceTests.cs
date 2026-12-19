using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Services.Event;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ScorerServiceTests
{
    #region Public Methods

    [Fact]
    public void ClearHelp_OpenCall_EndsItAndRaisesTheEvents()
    {
        var service = new ScorerService();
        service.RequestHelp(
            scorerId: "s1",
            label: "Station 1");

        var helpChanged = 0;
        var statusChanged = 0;
        service.OnHelpChanged += () => helpChanged++;
        service.OnStatusChanged += () => statusChanged++;

        service.ClearHelp("s1");

        Assert.False(service.IsHelpRequested("s1"));
        Assert.Empty(service.GetHelpRequests());
        Assert.Equal(1, helpChanged);
        Assert.Equal(1, statusChanged);
    }

    [Fact]
    public void ClearHelp_WithoutCall_RaisesNothing()
    {
        var service = new ScorerService();
        var raised = 0;
        service.OnHelpChanged += () => raised++;

        service.ClearHelp("s1");
        service.ClearHelp(" ");

        Assert.Equal(0, raised);
    }

    [Fact]
    public void GetHelpRequests_SeveralCalls_ListsTheOldestFirst()
    {
        var service = new ScorerService();

        service.RequestHelp(
            scorerId: "b",
            label: "Station B");

        Thread.Sleep(5);

        service.RequestHelp(
            scorerId: "a",
            label: "Station A");

        Assert.Equal(
            expected: ["Station B", "Station A"],
            actual: service.GetHelpRequests().Select(r => r.Label));
    }

    [Fact]
    public void NotifyRoundChanged_OpenCalls_AreCleared()
    {
        var service = new ScorerService();
        service.RequestHelp(
            scorerId: "s1",
            label: "Station 1");

        var roundChanged = 0;
        service.OnRoundChanged += () => roundChanged++;

        service.NotifyRoundChanged();

        Assert.Empty(service.GetHelpRequests());
        Assert.Equal(1, roundChanged);
    }

    [Fact]
    public void RequestHelp_BlankLabel_UsesTheScorerId()
    {
        var service = new ScorerService();

        service.RequestHelp(
            scorerId: " s1 ",
            label: " ");

        var request = Assert.Single(service.GetHelpRequests());
        Assert.Equal("s1", request.ScorerId);
        Assert.Equal("s1", request.Label);
    }

    [Fact]
    public void RequestHelp_BlankScorerId_IsIgnored()
    {
        var service = new ScorerService();

        service.RequestHelp(
            scorerId: "  ",
            label: "Station 1");

        Assert.Empty(service.GetHelpRequests());
    }

    [Fact]
    public void RequestHelp_StationCallsTwice_RaisesOnceAndKeepsTheFirstRequest()
    {
        var service = new ScorerService();
        var requests = new List<HelpRequest>();
        service.OnHelpRequested += requests.Add;

        service.RequestHelp(
            scorerId: "s1",
            label: "Station 1");

        service.RequestHelp(
            scorerId: "S1",
            label: "Other label");

        Assert.Single(requests);
        Assert.Equal("Station 1", Assert.Single(service.GetHelpRequests()).Label);
        Assert.True(service.IsHelpRequested("S1"));
    }

    #endregion Public Methods
}
