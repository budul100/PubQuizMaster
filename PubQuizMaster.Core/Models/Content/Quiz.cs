namespace PubQuizMaster.Core.Models.Content;

/// <summary>
/// Questions and answers of a quiz night, taken from the JSON export of the question editor.
/// Title and date of the export live on the quiz itself, see QuizImport.
/// Always replace the instance, never mutate it: EF detects changes by reference.
/// Stored as jsonb on the quiz and kept after completion for the read-only view and statistics.
/// </summary>
public sealed class Quiz
{
    #region Public Properties

    // Sorted by position after import
    public List<Round> Rounds { get; set; } = [];

    #endregion Public Properties

    #region Public Methods

    /// <summary>Rounds to play, without the tiebreaker questions.</summary>
    public Round[] GetPlayableRounds() => [.. Rounds.Where(r => !r.IsTiebreaker)];

    public Round? GetRound(int? position)
    {
        return position != null
            ? Rounds.FirstOrDefault(r => r.Position == position)
            : null;
    }

    /// <summary>Questions that decide ties, in the order of their rounds and positions.</summary>
    public Question[] GetTiebreakers()
    {
        return [.. Rounds
            .Where(r => r.IsTiebreaker)
            .OrderBy(r => r.Position)
            .SelectMany(r => r.Questions)];
    }

    #endregion Public Methods
}
