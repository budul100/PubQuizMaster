using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class QuizServiceTests(PostgresFixture postgres)
    : DatabaseBase(postgres)
{
    #region Public Methods

    [Fact]
    public async Task ActivateQuizAsync_OtherQuizLive_Throws()
    {
        await CreateLiveQuizAsync();
        var other = await Service.CreateQuizAsync(
            title: "Other",
            date: new DateOnly(2026, 2, 1),
            description: null,
            ct: Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.ActivateQuizAsync(
            quizId: other.Id,
            ct: Token));
    }

    [Fact]
    public async Task AddTeamAsync_SameNormalizedName_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Quiz, Me!");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.AddTeamAsync(
            quizNightId: quiz.Id,
            teamName: "quiz me",
            ct: Token));
    }

    [Fact]
    public async Task AddTeamAsync_OpenRound_AssignsTeamInSheetOrder()
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Charlie");
        await StartRoundAsync(quiz);

        var registration = await Service.AddTeamAsync(
            quizNightId: quiz.Id,
            teamName: "Bravo",
            ct: Token);
        var state = await Service.GetStateAsync(
            scorerId: Station,
            ct: Token);

        Assert.True(registration.AddedToOpenRound);
        Assert.Equal(
            expected: ["Alpha", "Bravo", "Charlie"],
            actual: state.AssignedTeams.Select(t => t.Name));
    }

    [Fact]
    public async Task CompleteQuizAsync_OpenRound_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        await StartRoundAsync(quiz);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.CompleteQuizAsync(
            quizId: quiz.Id,
            ct: Token));
    }

    [Fact]
    public async Task DeleteRoundAsync_RecordedAnswers_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var round = await StartRoundAsync(quiz);
        await RecordAsync(
            round: round,
            teamId: GetTeamId(quiz, "Alpha"),
            questionIndex: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.DeleteRoundAsync(
            roundId: round.Id,
            ct: Token));
    }

    [Fact]
    public async Task RecordAnswerAsync_FinalizedRound_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var round = await StartRoundAsync(quiz);
        await Service.FinalizeRoundAsync(
            roundId: round.Id,
            ct: Token);

        await Assert.ThrowsAsync<InvalidOperationException>(() => RecordAsync(
            round: round,
            teamId: GetTeamId(quiz, "Alpha"),
            questionIndex: 0));
    }

    [Fact]
    public async Task RecordAnswerAsync_SameCellTwice_KeepsLatestAnswer()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var round = await StartRoundAsync(quiz);
        var teamId = GetTeamId(quiz, "Alpha");

        await RecordAsync(
            round: round,
            teamId: teamId,
            questionIndex: 0);
        await RecordAsync(
            round: round,
            teamId: teamId,
            questionIndex: 0,
            isCorrect: false);

        await using var db = Factory.CreateDbContext();
        var answer = await db.Answers.SingleAsync(Token);

        Assert.Equal(
            expected: 0m,
            actual: answer.Value.GetScore());
    }

    [Fact]
    public async Task RemoveTeamAsync_RecordedAnswers_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var round = await StartRoundAsync(quiz);
        var teamId = GetTeamId(quiz, "Alpha");
        await RecordAsync(
            round: round,
            teamId: teamId,
            questionIndex: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.RemoveTeamAsync(
            quizId: quiz.Id,
            teamId: teamId,
            ct: Token));
    }

    [Fact]
    public async Task SetParticipantStatusAsync_ReactivatedInOpenRound_RejoinsStation()
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Bravo");
        await StartRoundAsync(quiz);
        var teamId = GetTeamId(quiz, "Bravo");

        await Service.SetParticipantStatusAsync(
            quizId: quiz.Id,
            teamId: teamId,
            isActive: false,
            isNonCompetitive: false,
            ct: Token);
        await Service.SetParticipantStatusAsync(
            quizId: quiz.Id,
            teamId: teamId,
            isActive: true,
            isNonCompetitive: false,
            ct: Token);
        var state = await Service.GetStateAsync(
            scorerId: Station,
            ct: Token);

        Assert.Contains(
            collection: state.AssignedTeams,
            filter: t => t.Id == teamId);
    }

    [Fact]
    public async Task StartRoundAsync_FirstRound_RemovesAbsentTeams()
    {
        var quiz = await CreateLiveQuizAsync("Alpha", "Bravo");
        await Service.SetParticipantStatusAsync(
            quizId: quiz.Id,
            teamId: GetTeamId(quiz, "Bravo"),
            isActive: false,
            isNonCompetitive: false,
            ct: Token);

        await StartRoundAsync(await GetQuizAsync(quiz.Id));
        var started = await GetQuizAsync(quiz.Id);

        Assert.Equal(
            expected: ["Alpha"],
            actual: started.ParticipatingTeams.Select(p => p.Team.Name));
    }

    [Fact]
    public async Task StartRoundAsync_OpenRoundExists_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        await StartRoundAsync(quiz);
        var started = await GetQuizAsync(quiz.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => StartRoundAsync(
            quiz: started,
            name: "Round 2"));
    }

    [Fact]
    public async Task StartRoundAsync_UnassignedActiveTeam_Throws()
    {
        var quiz = await CreateLiveQuizAsync("Alpha");
        var request = new RoundRequest(
            QuizId: quiz.Id,
            RoundName: "Round 1",
            Length: 5,
            IsFinal: false,
            Assignments: [new ScorerRequest(Station, "Scorer A", [])],
            ContentPosition: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.StartRoundAsync(
            request: request,
            ct: Token));
    }

    #endregion Public Methods
}
