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

    /// <summary>Heading of the podium slide, receives the title of the place (TitlePodiumFirst, TitlePodiumSecond, TitlePodiumThird).</summary>
    public string ShapeTitle { get; set; } = "Title";

    public string SlideAllPlacings { get; set; } = "AllPlacings";

    /// <summary>
    /// Hidden template slide of the podium, copied once for each of the places 3, 2 and 1
    /// (Title, Team1 to TeamN and Points).
    /// </summary>
    public string SlideAllPodium { get; set; } = "AllPodium";

    /// <summary>Prefix of the answer slides, followed by the question number (Answer1, Answer2, ...).</summary>
    public string SlideAnswerPrefix { get; set; } = "Answer";

    public string SlideGoodBye { get; set; } = "GoodBye";

    public string SlideRoundFirst { get; set; } = "RoundFirst";

    public string SlideRoundPlaces { get; set; } = "RoundPlaces";

    /// <summary>Hidden template slide, copied behind the placement slide for every tiebreaker.</summary>
    public string SlideTiebreaker { get; set; } = "Tiebreaker";

    /// <summary>Text of the shape Title on the podium slide of the winners.</summary>
    public string TitlePodiumFirst { get; set; } = "Platz 1";

    /// <summary>Text of the shape Title on the podium slide of second place.</summary>
    public string TitlePodiumSecond { get; set; } = "Platz 2";

    /// <summary>Text of the shape Title on the podium slide of third place.</summary>
    public string TitlePodiumThird { get; set; } = "Platz 3";

    #endregion Public Properties
}
