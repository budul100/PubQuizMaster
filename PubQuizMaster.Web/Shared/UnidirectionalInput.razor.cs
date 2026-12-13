using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace PubQuizMaster.Web.Shared;

/// <summary>
/// Debounced text field which never overwrites the input while the user is typing.
/// The placeholder must not be empty, the clear button is hidden via :placeholder-shown.
/// </summary>
public sealed partial class UnidirectionalInput
    : IDisposable
{
    #region Private Fields

    private CancellationTokenSource? debounceCts;
    private bool forceRender;
    private ElementReference inputRef;
    private bool isFocused;
    private string lastKnownValue = string.Empty;
    private string localValue = string.Empty;

    #endregion Private Fields

    #region Public Properties

    [Parameter(CaptureUnmatchedValues = true)] public Dictionary<string, object>? AdditionalAttributes { get; set; }

    [Parameter] public EventCallback<KeyboardEventArgs> OnKeyDown { get; set; }

    [Parameter, EditorRequired] public string Placeholder { get; set; } = string.Empty;

    [Parameter] public string Value { get; set; } = string.Empty;

    [Parameter] public EventCallback<string> ValueChanged { get; set; }

    #endregion Public Properties

    #region Public Methods

    public void Dispose()
    {
        debounceCts?.Cancel();
    }

    public async Task FocusAsync() => await inputRef.FocusAsync();

    #endregion Public Methods

    #region Protected Methods

    protected override void OnParametersSet()
    {
        if (Value == lastKnownValue)
        {
            return;
        }

        lastKnownValue = Value;

        if (!isFocused)
        {
            localValue = Value;
        }
    }

    protected override bool ShouldRender()
    {
        var result = forceRender || !isFocused;
        forceRender = false;

        return result;
    }

    #endregion Protected Methods

    #region Private Methods

    private async Task ClearAsync()
    {
        debounceCts?.Cancel();

        localValue = string.Empty;
        lastKnownValue = string.Empty;
        forceRender = true;
        StateHasChanged();

        await ValueChanged.InvokeAsync(localValue);
        await FocusAsync();
    }

    private async Task CommitAsync()
    {
        debounceCts?.Cancel();

        localValue = localValue.Trim();

        if (localValue == lastKnownValue)
        {
            return;
        }

        lastKnownValue = localValue;
        await ValueChanged.InvokeAsync(localValue);
    }

    private async Task HandleBlurAsync()
    {
        isFocused = false;
        await CommitAsync();
    }

    private void HandleFocus()
    {
        isFocused = true;
    }

    private async Task HandleInputAsync(ChangeEventArgs e)
    {
        localValue = e.Value?.ToString() ?? string.Empty;

        debounceCts?.Cancel();
        debounceCts = new CancellationTokenSource();
        var token = debounceCts.Token;

        try
        {
            await Task.Delay(
                millisecondsDelay: Constants.GlobalSearchDebounceMilliseconds,
                cancellationToken: token);

            lastKnownValue = localValue;
            await ValueChanged.InvokeAsync(localValue);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Superseded by newer input
        }
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs e)
    {
        if (e.Key == "Enter")
        {
            await CommitAsync();
        }

        await OnKeyDown.InvokeAsync(e);
    }

    #endregion Private Methods
}
