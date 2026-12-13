using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Services.Standings;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ResultServiceTests(PostgresFixture postgres)
    : DatabaseBase(postgres)
{
    #region Public Methods

    [Fact]
    public async Task RebuildAsync_CompletedQuiz_RanksTeamsByScore()
    {
        var quiz = await PlayQuizAsync(isBravoNonCompetitive: false);

        await CompleteAsync(quiz.Id);
        var results = await GetResultsAsync(quiz.Id);

        Assert.Equal(
            expected: [("Bravo", 2m, 1), ("Alpha", 1m, 2), ("Charlie", 0m, 3)],
            actual: results);
    }

    [Fact]
    public async Task RebuildAsync_CorrectionAfterCompletion_UpdatesRanks()
    {
        var quiz = await PlayQuizAsync(isBravoNonCompetitive: false);
        await CompleteAsync(quiz.Id);
        var round = (await GetQuizAsync(quiz.Id)).Rounds[0];
        var teamId = GetTeamId(quiz, "Charlie");

        await Service.UpdateAnswersAsync(
            roundId: round.Id,
            cellUpdates: new() { [(teamId, 0)] = true, [(teamId, 1)] = true, [(teamId, 2)] = true },
            ct: Token);
        var results = await GetResultsAsync(quiz.Id);

        Assert.Equal(
            expected: ("Charlie", 3m, 1),
            actual: results[0]);
    }

    [Fact]
    public async Task RebuildAsync_LegacyQuiz_KeepsResults()
    {
        var quiz = new Quiz { Title = "Import", IsLegacyImport = true, Status = QuizStatus.Completed };
        var team = new Team { Name = "Alpha", Normalized = "alpha" };

        await using var db = Factory.CreateDbContext();
        db.AddRange(quiz, team, new Result { QuizId = quiz.Id, TeamId = team.Id, TotalScore = 7m, Rank = 1 });
        await db.SaveChangesAsync(Token);

        await ResultService.RebuildAsync(
            db: db,
            quizIds: [quiz.Id],
            ct: Token);

        Assert.Equal(
            expected: [("Alpha", 7m, 1)],
            actual: await GetResultsAsync(quiz.Id));
    }

    [Fact]
    public async Task RebuildAsync_NonCompetitiveTeam_DoesNotPushOthersDown()
    {
        var quiz = await PlayQuizAsync(isBravoNonCompetitive: true);

        await CompleteAsync(quiz.Id);
        var results = await GetResultsAsync(quiz.Id);

        Assert.Equal(
            expected: [("Bravo", 2m, 1), ("Alpha", 1m, 1), ("Charlie", 0m, 2)],
            actual: results);
    }

    [Fact]
    public async Task RebuildAsync_ReopenedQuiz_RemovesResults()
    {
        var quiz = await PlayQuizAsync(isBravoNonCompetitive: false);
        await CompleteAsync(quiz.Id);

        await Service.ActivateQuizAsync(
            quizId: quiz.Id,
            ct: Token);

        Assert.Empty(await GetResultsAsync(quiz.Id));
    }

    #endregion Public Methods

    #region Private Methods

    private Task CompleteAsync(Guid quizId) => Service.CompleteQuizAsync(
        quizId: quizId,
        ct: Token);

    private async Task<(string Team, decimal Score, int? Rank)[]> GetResultsAsync(Guid quizId)
    {
        await using var db = Factory.CreateDbContext();

        var results = await db.Scores
            .AsNoTracking()
            .Where(s => s.QuizId == quizId)
            .Select(s => new { s.Team.Name, s.TotalScore, s.Rank })
            .ToArrayAsync(Token);

        return results
            .OrderByDescending(r => r.TotalScore)
            .Select(r => (r.Name, r.TotalScore, r.Rank))
            .ToArray();
    }

    /// <summary>One finalized round: Alpha 1 point, Bravo 2 points, Charlie none.</summary>
    private async Task<Quiz> PlayQuizAsync(bool isBravoNonCompetitive)
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Bravo", "Charlie");

        await Service.SetParticipantStatusAsync(
            quizId: quiz.Id,
            teamId: GetTeamId(quiz, "Bravo"),
            isActive: true,
            isNonCompetitive: isBravoNonCompetitive,
            ct: Token);

        var round = await StartRoundAsync(quiz);

        await RecordAsync(
            round: round,
            teamId: GetTeamId(quiz, "Alpha"),
            questionIndex: 0);
        await RecordAsync(
            round: round,
            teamId: GetTeamId(quiz, "Bravo"),
            questionIndex: 0);
        await RecordAsync(
            round: round,
            teamId: GetTeamId(quiz, "Bravo"),
            questionIndex: 1);

        await Service.FinalizeRoundAsync(
            roundId: round.Id,
            ct: Token);

        return quiz;
    }

    #endregion Private Methods
}
