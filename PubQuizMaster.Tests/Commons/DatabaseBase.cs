using Microsoft.EntityFrameworkCore;
using Npgsql;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Data;
using PubQuizMaster.Services.Event;
using PubQuizMaster.Services.Standings;
using Xunit;

namespace PubQuizMaster.Tests.Commons;

/// <summary>
/// Base class of the tests with database access. Every test gets its own empty database,
/// so tests do not see each other and can run in parallel.
/// </summary>
public abstract class DatabaseBase(PostgresFixture postgres)
    : Base, IAsyncLifetime
{
    #region Protected Fields

    protected const string Station = "abc";

    #endregion Protected Fields

    #region Protected Properties

    protected TestDbFactory Factory { get; private set; } = null!; // null!: set in InitializeAsync

    protected QuizService Service { get; private set; } = null!; // null!: set in InitializeAsync

    #endregion Protected Properties

    #region Public Methods

    public async ValueTask DisposeAsync()
    {
        await using var db = Factory.CreateDbContext();
        await db.Database.EnsureDeletedAsync(Token);

        GC.SuppressFinalize(this);
    }

    public async ValueTask InitializeAsync()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(await postgres.GetConnectionStringAsync(Token))
        {
            Database = $"test_{Guid.NewGuid():N}",
            Pooling = false
        };

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString.ConnectionString)
            .Options;

        Factory = new TestDbFactory(options);
        Service = new QuizService(
            dbFactory: Factory,
            teamService: new TeamService(Factory));

        await using var db = Factory.CreateDbContext();
        await db.Database.EnsureCreatedAsync(Token);
    }

    #endregion Public Methods

    #region Protected Methods

    /// <summary>A live quiz night with the given teams checked in.</summary>
    protected async Task<Quiz> CreateLiveQuizAsync(params string[] teamNames)
    {
        var quiz = await Service.CreateQuizAsync(
            title: "Quiz",
            date: new DateOnly(2026, 1, 1),
            description: null,
            ct: Token);

        await Service.ActivateQuizAsync(
            quizId: quiz.Id,
            ct: Token);

        foreach (var teamName in teamNames)
        {
            await Service.AddTeamAsync(
                quizNightId: quiz.Id,
                teamName: teamName,
                ct: Token);
        }

        return await GetQuizAsync(quiz.Id);
    }

    protected async Task<Quiz> GetQuizAsync(Guid quizId)
    {
        var result = await Service.GetQuizAsync(
            quizId: quizId,
            ct: Token);

        Assert.NotNull(result);

        return result;
    }

    protected static Guid GetTeamId(Quiz quiz, string teamName) => quiz.ParticipatingTeams
        .Single(p => p.Team.Name == teamName)
        .TeamId;

    /// <summary>Starts a round in which one station scores all active teams.</summary>
    protected async Task<Round> StartRoundAsync(Quiz quiz, string name = "Round 1")
    {
        var teamIds = quiz.ParticipatingTeams
            .Where(p => p.IsActive)
            .Select(p => p.TeamId)
            .ToList();

        var request = new RoundRequest(
            QuizId: quiz.Id,
            RoundName: name,
            Length: 5,
            IsFinal: false,
            Assignments: [new ScorerRequest(Station, "Scorer A", teamIds)],
            ContentPosition: null);

        return await Service.StartRoundAsync(
            request: request,
            ct: Token);
    }

    protected Task RecordAsync(Round round, Guid teamId, int questionIndex, bool isCorrect = true)
    {
        return Service.RecordAnswerAsync(
            roundId: round.Id,
            teamId: teamId,
            questionIndex: questionIndex,
            isCorrect: isCorrect,
            scorerId: Station,
            ct: Token);
    }

    #endregion Protected Methods
}
