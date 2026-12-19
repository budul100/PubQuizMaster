namespace PubQuizMaster.Core.Models;

/// <summary>
/// App settings that the admin changes at runtime, stored in the settings override file.
/// Names of the slides and shapes the presentation export looks for in the uploaded template.
/// A blank value falls back to the default.
/// </summary>
public sealed record Settings
{
    #region Public Properties

    public string ShapeAverage { get; set; } = "Average";

    public string ShapePoints { get; set; } = "Points";

    public string ShapePositions { get; set; } = "Positions";

    /// <summary>Marks the question slides of a round.</summary>
    public string ShapeQuestion { get; set; } = "Question";

    /// <summary>Prefix of the winner shapes, followed by a number (Team1, Team2, ...).</summary>
    public string ShapeTeamPrefix { get; set; } = "Team";

    public string ShapeTeams { get; set; } = "Teams";

    public string ShapeTiebreakerAnswer { get; set; } = "Answer";

    public string ShapeTiebreakerQuestion { get; set; } = "Question";

    public string SlideAllFirst { get; set; } = "AllFirst";

    public string SlideAllPlacings { get; set; } = "AllPlacings";

    public string SlideAllSecond { get; set; } = "AllSecond";

    public string SlideAllThird { get; set; } = "AllThird";

    /// <summary>Prefix of the answer slides, followed by the question number (Answer1, Answer2, ...).</summary>
    public string SlideAnswerPrefix { get; set; } = "Answer";

    public string SlideGoodBye { get; set; } = "GoodBye";

    public string SlideRoundFirst { get; set; } = "RoundFirst";

    public string SlideRoundPlaces { get; set; } = "RoundPlaces";

    /// <summary>Hidden template slide, copied behind the placement slide for every tiebreaker.</summary>
    public string SlideTiebreaker { get; set; } = "Tiebreaker";

    #endregion Public Properties
}
