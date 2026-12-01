using PubQuizMaster.Core.Helpers;
using PubQuizMasterTests.Commons;
using Xunit;

namespace PubQuizMasterTests;

public class HelperTests
    : Base
{
    #region Public Methods

    [Fact]
    public void Today_Always_IsWithinOneDayOfUtc()
    {
        var utc = DateOnly.FromDateTime(DateTime.UtcNow).DayNumber;

        Assert.InRange(LocalClock.Today.DayNumber, utc - 1, utc + 1);
    }

    [Fact]
    public async Task TriggerAsync_BurstWhileRunning_RunsExactlyOnceMore()
    {
        var count = 0;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var reload = new CoalescingReload(TimeSpan.FromMilliseconds(10));

        Func<Task> work = async () =>
        {
            if (Interlocked.Increment(ref count) == 1)
            {
                await release.Task;
            }
        };

        var first = reload.TriggerAsync(work);

        for (var i = 0; i < 5; i++)
        {
            await reload.TriggerAsync(work);
        }

        release.SetResult();
        await first.WaitAsync(TimeSpan.FromSeconds(5), Token);

        Assert.Equal(2, count);
    }

    [Fact]
    public async Task TriggerAsync_SingleTrigger_RunsOnce()
    {
        var count = 0;
        using var reload = new CoalescingReload(TimeSpan.FromMilliseconds(10));

        await reload.TriggerAsync(() =>
        {
            count++;
            return Task.CompletedTask;
        }).WaitAsync(TimeSpan.FromSeconds(5), Token);

        Assert.Equal(1, count);
    }

    #endregion Public Methods
}
