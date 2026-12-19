using Microsoft.AspNetCore.Components;
using PubQuizMaster.Core.Models.Content;
using PubQuizMaster.Core.Records.Event;

namespace PubQuizMaster.Web.Components.Event;

/// <summary>
/// Asks which ties of an export get a tiebreaker question. Shown only if the export has ties.
/// </summary>
public sealed partial class TiebreakerModal
{
    #region Private Fields

    private bool[] checks = [];
    private bool wasOpen;

    #endregion Private Fields

    #region Public Properties

    /// <summary>The round is the final of the night: all its ties start ticked.</summary>
    [Parameter] public bool IsFinal { get; set; }

    [Parameter] public bool IsOpen { get; set; }

    [Parameter] public EventCallback OnCanceled { get; set; }

    [Parameter] public EventCallback<Tie[]> OnConfirmed { get; set; }

    /// <summary>Tiebreaker questions left for this round in file order, behind the ones earlier rounds have used.</summary>
    [Parameter] public Question[] Questions { get; set; } = [];

    [Parameter] public Tie[] Ties { get; set; } = [];

    /// <summary>Number of questions the last export of the round has used, 0 if none or not exported yet.</summary>
    [Parameter] public int Used { get; set; }

    #endregion Public Properties

    #region Private Properties

    private int Available => Questions.Length;

    private int CheckedCount => checks.Count(c => c);

    /// <summary>Questions that stay for the next rounds: the ticked ties use one each.</summary>
    private int LeftAfterExport => Math.Max(0, Available - CheckedCount);

    #endregion Private Properties

    #region Protected Methods

    protected override void OnParametersSet()
    {
        // The ticks start once per opening: all ties as far as questions are left. Only in the final round
        // every tie is ticked, otherwise as many as the last export of the round has used
        if (IsOpen && !wasOpen)
        {
            checks = [.. Ties.Select((_, index) => index < Available && (IsFinal || Used == 0 || index < Used))];
        }

        wasOpen = IsOpen;
    }

    #endregion Protected Methods

    #region Private Methods

    private Task Cancel() => OnCanceled.InvokeAsync();

    private Task ConfirmAsync()
    {
        Tie[] selected = [.. Ties.Where((_, index) => checks[index])];

        return OnConfirmed.InvokeAsync(selected);
    }

    /// <summary>The question a tie gets: ticked ties take the questions in order, so it depends on the ticks above it.</summary>
    private Question? GetQuestion(int index)
    {
        var position = checks.Take(index).Count(c => c);

        return checks[index] && position < Questions.Length
            ? Questions[position]
            : null;
    }

    #endregion Private Methods
}
