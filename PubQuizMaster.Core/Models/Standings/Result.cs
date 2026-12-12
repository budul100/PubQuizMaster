using PubQuizMaster.Core.Models.Event;

namespace PubQuizMaster.Core.Models.Standings;

/// <summary>
/// Total score of a team for one quiz night. Imported for legacy nights,
/// materialized by ResultService when a live night is completed.
/// </summary>
public sealed class Result
{
    #region Public Properties

    public Guid Id { get; set; } = Guid.NewGuid();

    // null!: navigation, set by EF when included
    public Quiz Quiz { get; set; } = null!;

    public Guid QuizId { get; set; }

    public int? Rank { get; set; }

    // null!: navigation, set by EF when included
    public Team Team { get; set; } = null!;

    public Guid TeamId { get; set; }

    public decimal TotalScore { get; set; }

    #endregion Public Properties
}
