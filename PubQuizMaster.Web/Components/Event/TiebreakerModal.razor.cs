using Microsoft.AspNetCore.Components;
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

    /// <summary>Tiebreaker questions left for this round, behind the ones earlier rounds have used.</summary>
    [Parameter] public int Available { get; set; }

    [Parameter] public bool IsOpen { get; set; }

    [Parameter] public EventCallback OnCanceled { get; set; }

    [Parameter] public EventCallback<Tie[]> OnConfirmed { get; set; }

    [Parameter] public Tie[] Ties { get; set; } = [];

    /// <summary>Number of questions the last export of the round has used, 0 if none or not exported yet.</summary>
    [Parameter] public int Used { get; set; }

    #endregion Public Properties

    #region Private Properties

    private int CheckedCount => checks.Count(c => c);

    #endregion Private Properties

    #region Protected Methods

    protected override void OnParametersSet()
    {
        // The ticks start once per opening: all ties as far as questions are left,
        // or as many as the last export of the round has used
        if (IsOpen && !wasOpen)
        {
            checks = [.. Ties.Select((_, index) => index < Available && (Used == 0 || index < Used))];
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

    #endregion Private Methods
}
