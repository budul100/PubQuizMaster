using Xunit;

namespace PubQuizMaster.Tests.Commons;

/// <summary>
/// Shared base class for all test classes.
/// </summary>
public abstract class Base
{
    /// <summary>
    /// Cancellation token of the running test, signalled when the run is cancelled or times out.
    /// </summary>
    protected static CancellationToken Token => TestContext.Current.CancellationToken;
}
