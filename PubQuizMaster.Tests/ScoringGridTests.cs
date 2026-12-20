using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ScoringGridTests
    : Base
{
    #region Public Methods

    [Fact]
    public void FindOpen_AfterLastPosition_ReturnsNull()
    {
        var grid = new ScoringGrid(
            Mode: ScoringMode.ByQuestion,
            TeamCount: 2,
            QuestionCount: 2);

        Assert.Null(grid.FindOpen(
            afterPosition: 3,
            isOpenChecker: (_, _) => true));
    }

    [Fact]
    public void FindOpen_AnsweredCellsOfTheOtherMode_AreSkipped()
    {
        // Sheet 0 was scored completely by team, the scorer then continues by question
        var grid = new ScoringGrid(ScoringMode.ByQuestion, 3, 2);
        Func<int, int, bool> isOpenChecker = (teamIndex, _) => teamIndex != 0;

        Assert.Equal(1, grid.FindOpen(
            afterPosition: -1,
            isOpenChecker: isOpenChecker));
        Assert.Equal(4, grid.FindOpen(
            afterPosition: 3,
            isOpenChecker: isOpenChecker));
        Assert.Equal(5, grid.FindOpen(
            afterPosition: 4,
            isOpenChecker: isOpenChecker));
    }

    [Fact]
    public void FindOpen_NothingOpen_ReturnsNull()
    {
        var grid = new ScoringGrid(ScoringMode.ByTeam, 3, 2);

        Assert.Null(grid.FindOpen(
            afterPosition: -1,
            isOpenChecker: (_, _) => false));
    }

    [Fact]
    public void GetCell_ByQuestion_WalksAllSheetsBeforeTheNextQuestion()
    {
        var grid = new ScoringGrid(ScoringMode.ByQuestion, 3, 2);

        Assert.Equal(
            expected: [(0, 0), (1, 0), (2, 0), (0, 1), (1, 1), (2, 1)],
            actual: Enumerable.Range(0, grid.Count).Select(grid.GetCell));
    }

    [Fact]
    public void GetCell_ByTeam_WalksAllQuestionsBeforeTheNextSheet()
    {
        var grid = new ScoringGrid(ScoringMode.ByTeam, 3, 2);

        Assert.Equal(
            expected: [(0, 0), (0, 1), (1, 0), (1, 1), (2, 0), (2, 1)],
            actual: Enumerable.Range(0, grid.Count).Select(grid.GetCell));
    }

    [Theory]
    [InlineData(ScoringMode.ByQuestion)]
    [InlineData(ScoringMode.ByTeam)]
    public void GetPosition_InvertsGetCell(ScoringMode mode)
    {
        var grid = new ScoringGrid(mode, 4, 5);

        for (var position = 0; position < grid.Count; position++)
        {
            var (teamIndex, questionIndex) = grid.GetCell(position);

            Assert.Equal(position, grid.GetPosition(teamIndex, questionIndex));
        }
    }

    #endregion Public Methods
}
