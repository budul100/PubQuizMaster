using PubQuizMaster.Core.Models.Content;
using PubQuizMaster.Core.Models.Standings;

namespace PubQuizMaster.Web.Helpers;

/// <summary>
/// Sample round for the practice mode of the scorer page. Lives only in the page,
/// nothing is stored and the dashboard only sees the station as practicing.
/// The texts follow the language of the scorer page.
/// </summary>
public static class PracticeRound
{
    #region Private Fields

    private static readonly string[] answersArray = ["Canberra", "Mars", "6", "1989", "11"];
    private static readonly string[] teamsArray = ["Alpha", "Bravo", "Charlie", "Delta"];

    #endregion Private Fields

    #region Public Methods

    public static Round CreateContent(ScorerTexts texts)
    {
        return new Round
        {
            Position = 0,
            Questions =
            [
                .. answersArray.Select((answer, index) => new Question
                {
                    Position = index + 1,
                    Category = texts[$"Practice.Q{index + 1}.Category"],
                    Text = texts[$"Practice.Q{index + 1}.Text"],
                    Answer = answer,
                }),
            ],
        };
    }

    public static Core.Models.Event.Round CreateRound(ScorerTexts texts) => new()
    {
        Id = Guid.Empty,
        Name = texts["Practice.Badge"],
        Length = answersArray.Length,
    };

    /// <summary>
    /// The station's own preliminary teams, so the scorer also practices sorting the real stack.
    /// Fictional teams if the station has none yet.
    /// </summary>
    public static List<Team> CreateTeams(IEnumerable<Team>? previewTeams, ScorerTexts texts)
    {
        var teams = previewTeams?.ToList() ?? [];

        return teams.Count > 0
            ? teams
            : [.. teamsArray.Select(name => new Team { Name = $"{texts["Practice.Team"]} {name}" })];
    }

    #endregion Public Methods
}
