namespace PubQuizMaster.Core.Models.Standings;

public sealed class Team
{
    #region Public Properties

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Whether the team is out of competition in the all-time standings (e.g. the bar team).
    /// Independent of the per-night flag on the participant.
    /// </summary>
    public bool IsNonCompetitive { get; set; } = false;

    /// <summary>
    /// Entered in the team registry or imported. Such teams stay even if no quiz night refers to them,
    /// teams registered for a night are removed again when they never play.
    /// </summary>
    public bool IsRegistered { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Normalized { get; set; } = string.Empty;

    public List<Result> Results { get; set; } = [];

    #endregion Public Properties
}
