namespace PubQuizMaster.Core.Helpers;

/// <summary>
/// Coalesces bursts of change notifications into few reloads. The first trigger runs right away,
/// triggers arriving while a reload runs (or within the minimum interval after it) are merged
/// into exactly one follow-up reload.
/// </summary>
public sealed class CoalescingReload(TimeSpan minInterval)
    : IDisposable
{
    #region Private Fields

    private readonly CancellationTokenSource cts = new();
    private readonly Lock gate = new();

    private bool isDirty;
    private bool isRunning;

    #endregion Private Fields

    #region Public Methods

    /// <summary>Stops a pending follow-up reload.</summary>
    public void Dispose()
    {
        cts.Cancel();
    }

    /// <summary>
    /// Requests a reload. Returns when this call is done with its work: immediately if another
    /// call already owns the loop, otherwise after the loop ran dry.
    /// </summary>
    public async Task TriggerAsync(Func<Task> reload)
    {
        lock (gate)
        {
            if (isRunning)
            {
                isDirty = true;
                return;
            }

            isRunning = true;
        }

        try
        {
            while (true)
            {
                lock (gate)
                {
                    isDirty = false;
                }

                await reload();
                await Task.Delay(minInterval, cts.Token);

                // Checked and released in one step, otherwise a trigger in between would be lost
                lock (gate)
                {
                    if (!isDirty)
                    {
                        isRunning = false;
                        return;
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            ReleaseLoop();
        }
        catch
        {
            ReleaseLoop();
            throw;
        }
    }

    #endregion Public Methods

    #region Private Methods

    private void ReleaseLoop()
    {
        lock (gate)
        {
            isRunning = false;
        }
    }

    #endregion Private Methods
}
