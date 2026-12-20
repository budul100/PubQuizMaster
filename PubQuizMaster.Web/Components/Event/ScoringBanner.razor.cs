using Microsoft.AspNetCore.Components;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Records.Event;

namespace PubQuizMaster.Web.Components.Event;

public sealed partial class ScoringBanner
{
    #region Private Fields

    private Scorer? zoomAssignment;

    #endregion Private Fields

    #region Public Properties

    [Parameter] public bool IsProcessing { get; set; }

    [Parameter] public EventCallback OnFinalizeRound { get; set; }

    // null!: set by the parent, see EditorRequired
    [Parameter, EditorRequired] public Round Round { get; set; } = null!;

    #endregion Public Properties

    #region Private Properties

    /// <summary>Labels of the stations that still sort or score, in the order of the cards.</summary>
    private string[] ActiveLabels => [.. Round.Assignments
        .Where(a => SessionService.IsScoringActive(
            roundId: Round.Id,
            scorerId: a.ScorerId))
        .Select(a => a.Label)
        .Order(StringComparer.OrdinalIgnoreCase)];

    private string FinalizeTitle
    {
        get
        {
            if (IsComplete)
            {
                return "Finalize Round";
            }

            var active = ActiveLabels;

            return active.Length > 0
                ? $"Finalize Round (still scoring: {string.Join(", ", active)})"
                : "Finalize Round (not all answers recorded)";
        }
    }

    /// <summary>
    /// Same rule as the confirmation on the dashboard: every answer recorded and
    /// no station still sorting or scoring. Only colors the button, it never blocks.
    /// </summary>
    private bool IsComplete => Round.Answers.Count >= TeamCount * Round.Length
        && !SessionService.IsScoringActive(
            roundId: Round.Id,
            scorerIds: Round.Assignments.Select(a => a.ScorerId));

    /// <summary>Teams of the round, including late registrations without a scorer assignment.</summary>
    private int TeamCount => Round.GetTeamIds().Length;

    #endregion Private Properties

    #region Private Methods

    private string GetPositionText(ScorerStatus? status, Scorer assignment)
    {
        if (status == null)
        {
            return "Not connected";
        }

        // Status still refers to a previous round: scorer has not picked up the new one yet
        if (status.RoundId != Round.Id)
        {
            return "Waiting for round";
        }

        return status.Phase switch
        {
            ScoringType.Sorting => "Sorting sheets",

            ScoringType.Scoring => $"Q {status.QuestionIndex + 1}/{Round.Length} \u00B7 Sheet {status.TeamIndex + 1}/{assignment.TeamIds.Count}",

            ScoringType.Reviewing => "Reviewing overview",

            _ => "Idle"
        };
    }

    private string GetScorerStationUrl(string scorerId)
    {
        var baseUri = Nav.BaseUri.TrimEnd('/');
        return $"{baseUri}/scorer/{Uri.EscapeDataString(scorerId)}";
    }

    #endregion Private Methods
}
