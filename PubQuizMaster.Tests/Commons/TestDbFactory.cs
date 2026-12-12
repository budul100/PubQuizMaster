using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Data;

namespace PubQuizMaster.Tests.Commons;

public sealed class TestDbFactory(DbContextOptions<AppDbContext> options)
    : IDbContextFactory<AppDbContext>
{
    #region Public Methods

    public AppDbContext CreateDbContext() => new(options);

    #endregion Public Methods
}
