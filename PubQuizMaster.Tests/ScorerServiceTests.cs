using PubQuizMaster.Core.Enums;
using PubQuizMaster.Services.Event;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ScorerServiceTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Disconnect_LastInstance_MarksStationOffline()
    {
        var service = new ScorerService();
        var instanceId = Guid.NewGuid();
        service.ReportProgress("S1", instanceId, ScoringType.Scoring, Guid.NewGuid(), 0, 0);

        service.Disconnect("S1", instanceId);

        Assert.False(service.IsConnected("S1"));
    }

    [Fact]
    public void GetStatus_UnknownScorer_ReturnsNull()
    {
        var service = new ScorerService();

        Assert.Null(service.GetStatus("unknown"));
    }

    [Fact]
    public void IsScoringActive_OtherRound_ReturnsFalse()
    {
        var service = new ScorerService();
        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Scoring, Guid.NewGuid(), 0, 0);

        Assert.False(service.IsScoringActive(Guid.NewGuid(), ["S1"]));
    }

    [Fact]
    public void IsScoringActive_StationReviewing_ReturnsFalse()
    {
        var service = new ScorerService();
        var roundId = Guid.NewGuid();
        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Reviewing, roundId, 0, 0);

        Assert.False(service.IsScoringActive(roundId, ["S1"]));
    }

    [Fact]
    public void IsScoringActive_StationScoringRound_ReturnsTrue()
    {
        var service = new ScorerService();
        var roundId = Guid.NewGuid();
        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Scoring, roundId, 0, 0);

        Assert.True(service.IsScoringActive(roundId, ["S1"]));
    }

    [Fact]
    public void ReportProgress_Called_RaisesStatusChanged()
    {
        var service = new ScorerService();
        var raised = 0;
        service.OnStatusChanged += () => raised++;

        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Idle, null, 0, 0);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void ReportProgress_DifferentCaseScorerId_SharesStatus()
    {
        var service = new ScorerService();
        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Scoring, Guid.NewGuid(), 3, 1);

        var status = service.GetStatus("s1");

        Assert.NotNull(status);
        Assert.Equal(3, status.QuestionIndex);
    }

    [Fact]
    public void ReportProgress_NewInstance_MarksStationOnline()
    {
        var service = new ScorerService();

        service.ReportProgress("S1", Guid.NewGuid(), ScoringType.Sorting, null, 0, 0);

        Assert.True(service.IsConnected("S1"));
    }

    #endregion Public Methods
}
