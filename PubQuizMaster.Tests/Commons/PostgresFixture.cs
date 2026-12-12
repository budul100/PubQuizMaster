using Testcontainers.PostgreSql;
using Xunit;

namespace PubQuizMaster.Tests.Commons;

/// <summary>One PostgreSQL container for the whole test run, started on first use. Needs Docker.</summary>
public sealed class PostgresFixture
    : IAsyncLifetime
{
    #region Private Fields

    // Same image as docker-compose
    private const string Image = "postgres:16-alpine";

    private readonly SemaphoreSlim startLock = new(1, 1);

    private PostgreSqlContainer? container;

    #endregion Private Fields

    #region Public Methods

    public async ValueTask DisposeAsync()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
        }

        startLock.Dispose();
    }

    /// <summary>Connection string of the server. Tests without database access never start the container.</summary>
    public async Task<string> GetConnectionStringAsync(CancellationToken ct)
    {
        await startLock.WaitAsync(ct);

        try
        {
            if (container is null)
            {
                var created = new PostgreSqlBuilder(Image).Build();
                await created.StartAsync(ct);
                container = created;
            }

            return container.GetConnectionString();
        }
        finally
        {
            startLock.Release();
        }
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    #endregion Public Methods
}
