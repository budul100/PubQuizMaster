using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Standings;

namespace PubQuizMaster.Core.Models.Event;

public sealed class Quiz
{
    #region Public Properties

    public Content.Quiz? Content { get; set; }

    public DateOnly Date { get; set; } = PubQuizMaster.Core.Helpers.LocalClock.Today;

    public string? Description { get; set; }

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Number of questions of an imported night, null if unknown. Live nights count their rounds.</summary>
    public int? ImportedQuestionCount { get; set; }

    /// <summary>Number of rounds of an imported night, null if unknown.</summary>
    public int? ImportedRoundCount { get; set; }

    public bool IsLegacyImport { get; set; }

    public List<Participant> ParticipatingTeams { get; set; } = [];

    // Team totals: imported for legacy nights, materialized on completion for live nights
    public List<Result> Results { get; set; } = [];

    // Live quiz structure (empty if IsLegacyImport is true)
    public List<Round> Rounds { get; set; } = [];

    // Scorer stations of the night, available before the first round
    public List<ScorerStation> Stations { get; set; } = [];

    public QuizStatus Status { get; set; } = QuizStatus.Planned;

    public string Title { get; set; } = string.Empty;

    #endregion Public Properties

    #region Public Methods

    /// <summary>
    /// Index of the first tiebreaker question the given round may use: the questions that the
    /// rounds before it have used are gone. Requires Rounds to be loaded.
    /// </summary>
    public int GetTiebreakerStart(Guid roundId)
    {
        return Rounds
            .OrderBy(r => r.CreatedAt)
            .TakeWhile(r => r.Id != roundId)
            .Sum(r => r.TiebreakerCount);
    }

    #endregion Public Methods
}
