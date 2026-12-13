using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Records.Import;
using PubQuizMaster.Services.Import;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ImportServiceTests(PostgresFixture postgres)
    : DatabaseBase(postgres)
{
    #region Private Fields

    private static readonly DateTime night = new(2025, 3, 7);

    #endregion Private Fields

    #region Public Methods

    [Fact]
    public async Task ImportFromExcelAsync_NewRows_CreatesQuizTeamsAndResults()
    {
        var summary = await ImportAsync(
            [night, "March", null, 1, "Alpha", 30],
            [night, "March", null, 2, "Bravo", 20]);

        Assert.Equal(
            expected: (1, 2, 2),
            actual: (summary.QuizzesCreated, summary.TeamsCreated, summary.ResultsCreated));

        await using var db = Factory.CreateDbContext();

        Assert.All(
            collection: await db.Teams.ToArrayAsync(Token),
            action: t => Assert.True(t.IsRegistered));
    }

    [Fact]
    public async Task ImportFromExcelAsync_SameFileTwice_ChangesNothing()
    {
        object?[] row = [night, "March", null, 1, "Alpha", 30];
        await ImportAsync(row);

        var summary = await ImportAsync(row);

        Assert.Equal(
            expected: (0, 0, 0, 1),
            actual: (summary.QuizzesCreated, summary.TeamsCreated, summary.ResultsCreated, summary.ResultsUnchanged));
    }

    [Fact]
    public async Task ImportFromExcelAsync_GermanTextDateAndDecimalComma_AreRead()
    {
        await ImportAsync(["07.03.2025", "March", null, 1, "Alpha", "12,5"]);

        await using var db = Factory.CreateDbContext();
        var result = await db.Scores
            .Include(s => s.Quiz)
            .SingleAsync(Token);

        Assert.Equal(
            expected: (new DateOnly(2025, 3, 7), 12.5m),
            actual: (result.Quiz.Date, result.TotalScore));
    }

    [Fact]
    public async Task ImportFromExcelAsync_InvalidDate_WarnsAndSkipsRow()
    {
        var summary = await ImportAsync(["soon", "March", null, 1, "Alpha", 30]);

        Assert.Single(summary.Warnings);
        Assert.Equal(
            expected: 0,
            actual: summary.ResultsCreated);
    }

    [Fact]
    public async Task ImportFromExcelAsync_TeamTwicePerNight_WarnsAndKeepsFirstRow()
    {
        var summary = await ImportAsync(
            [night, "March", null, 1, "Alpha", 30],
            [night, "March", null, 2, "alpha!", 20]);

        Assert.Single(summary.Warnings);
        Assert.Equal(
            expected: 1,
            actual: summary.ResultsCreated);
    }

    [Fact]
    public async Task ImportFromExcelAsync_NightExistsAsLiveQuiz_SkipsRow()
    {
        await Service.CreateQuizAsync(
            title: "March",
            date: DateOnly.FromDateTime(night),
            description: null,
            ct: Token);

        var summary = await ImportAsync([night, "March", null, 1, "Alpha", 30]);

        Assert.Single(summary.Warnings);
        Assert.Equal(
            expected: 0,
            actual: summary.QuizzesCreated);
    }

    #endregion Public Methods

    #region Private Methods

    private async Task<ImportSummary> ImportAsync(params object?[][] rows)
    {
        await using var stream = Workbook.Create(rows);
        var service = new ImportService(Factory);

        return await service.ImportFromExcelAsync(
            excelStream: stream,
            ct: Token);
    }

    #endregion Private Methods
}
