using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Core.Records.Standings;
using PubQuizMaster.Services.Standings;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class TeamServiceTests(PostgresFixture postgres)
    : DatabaseBase(postgres)
{
    #region Private Properties

    private TeamService Teams => new(Factory);

    #endregion Private Properties

    #region Public Methods

    [Fact]
    public async Task CreateTeamAsync_NewName_IsRegistered()
    {
        var team = await CreateAsync("Alpha");

        Assert.True(team.IsRegistered);
    }

    [Fact]
    public async Task CreateTeamAsync_SameNormalizedName_Throws()
    {
        await CreateAsync("Quiz, Me!");

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync("quiz me"));
    }

    [Fact]
    public async Task MergeTeamsAsync_OpenRound_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Bravo");
        await StartRoundAsync(quiz);

        await Assert.ThrowsAsync<InvalidOperationException>(() => MergeAsync(
            sourceTeamId: GetTeamId(quiz, "Alpha"),
            targetTeamId: GetTeamId(quiz, "Bravo")));
    }

    [Fact]
    public async Task MergeTeamsAsync_RegisteredSource_TargetBecomesRegistered()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var source = await CreateAsync("Bravo");
        var target = GetTeamId(quiz, "Alpha");

        await MergeAsync(
            sourceTeamId: source.Id,
            targetTeamId: target);

        await using var db = Factory.CreateDbContext();

        Assert.True((await db.Teams.SingleAsync(Token)).IsRegistered);
    }

    [Fact]
    public async Task MergeTeamsAsync_SameAnswerCell_KeepsTargetAnswer()
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Bravo");
        var round = await StartRoundAsync(quiz);
        var source = GetTeamId(quiz, "Alpha");
        var target = GetTeamId(quiz, "Bravo");

        await RecordAsync(
            round: round,
            teamId: source,
            questionIndex: 0);
        await RecordAsync(
            round: round,
            teamId: source,
            questionIndex: 1);
        await RecordAsync(
            round: round,
            teamId: target,
            questionIndex: 0,
            isCorrect: false);
        await Service.FinalizeRoundAsync(
            roundId: round.Id,
            ct: Token);

        var merge = await MergeAsync(
            sourceTeamId: source,
            targetTeamId: target);

        await using var db = Factory.CreateDbContext();
        var answers = await db.Answers
            .AsNoTracking()
            .OrderBy(a => a.QuestionIndex)
            .ToArrayAsync(Token);

        Assert.Equal(
            expected: 1,
            actual: merge.MovedAnswers);
        Assert.Equal(
            expected: 1,
            actual: merge.DroppedAnswers);
        Assert.All(
            collection: answers,
            action: a => Assert.Equal(target, a.TeamId));
        Assert.Equal(
            expected: [0m, 1m],
            actual: answers.Select(a => a.Value.GetScore()));
        Assert.False(await db.Teams.AnyAsync(t => t.Id == source, Token));
    }

    [Fact]
    public async Task MergeTeamsAsync_SameTeam_Throws()
    {
        var team = await CreateAsync("Alpha");

        await Assert.ThrowsAsync<InvalidOperationException>(() => MergeAsync(
            sourceTeamId: team.Id,
            targetTeamId: team.Id));
    }

    [Fact]
    public async Task RemoveTeamAsync_RegisteredTeam_IsKept()
    {
        await CreateAsync("Alpha");
        var quiz = await CreateLiveQuizAsync("Alpha");

        await Service.RemoveTeamAsync(
            quizId: quiz.Id,
            teamId: GetTeamId(quiz, "Alpha"),
            ct: Token);

        Assert.Single(await Teams.GetTeamsAsync(Token));
    }

    [Fact]
    public async Task RemoveTeamAsync_TeamCreatedForTheNight_IsDeleted()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");

        await Service.RemoveTeamAsync(
            quizId: quiz.Id,
            teamId: GetTeamId(quiz, "Alpha"),
            ct: Token);

        Assert.Empty(await Teams.GetTeamsAsync(Token));
    }

    [Fact]
    public async Task RenameTeamAsync_NameOfOtherTeam_Throws()
    {
        await CreateAsync("Alpha");
        var other = await CreateAsync("Bravo");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Teams.RenameTeamAsync(
            teamId: other.Id,
            newName: "ALPHA",
            ct: Token));
    }

    #endregion Public Methods

    #region Private Methods

    private Task<Team> CreateAsync(string name) => Teams.CreateTeamAsync(
        name: name,
        ct: Token);

    private Task<TeamMerge> MergeAsync(Guid sourceTeamId, Guid targetTeamId)
    {
        return Teams.MergeTeamsAsync(
            sourceTeamId: sourceTeamId,
            targetTeamId: targetTeamId,
            ct: Token);
    }

    #endregion Private Methods
}
