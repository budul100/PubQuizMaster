using PubQuizMaster.Core.Helpers;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class CoalescingReloadTests
    : Base
{
    #region Private Fields

    private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int count;

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public async Task TriggerAsync_BurstWhileRunning_RunsExactlyOnceMore()
    {
        using var reload = new CoalescingReload(TimeSpan.FromMilliseconds(10));

        var first = reload.TriggerAsync(ReloadAsync);

        for (var i = 0; i < 5; i++)
        {
            await reload.TriggerAsync(ReloadAsync);
        }

        release.SetResult();
        await first.WaitAsync(
            timeout: TimeSpan.FromSeconds(5),
            cancellationToken: Token);

        Assert.Equal(
            expected: 2,
            actual: count);
    }

    [Fact]
    public async Task TriggerAsync_SingleTrigger_RunsOnce()
    {
        release.SetResult();
        using var reload = new CoalescingReload(TimeSpan.FromMilliseconds(10));

        await reload
            .TriggerAsync(ReloadAsync)
            .WaitAsync(
                timeout: TimeSpan.FromSeconds(5),
                cancellationToken: Token);

        Assert.Equal(
            expected: 1,
            actual: count);
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>The first run blocks until the test releases it.</summary>
    private async Task ReloadAsync()
    {
        if (Interlocked.Increment(ref count) == 1)
        {
            await release.Task;
        }
    }

    #endregion Private Methods
}
