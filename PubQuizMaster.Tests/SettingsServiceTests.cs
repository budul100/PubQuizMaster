using PubQuizMaster.Core.Models;
using PubQuizMaster.Services.Common;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class SettingsServiceTests
    : IDisposable
{
    #region Private Fields

    private readonly string directory = Path.Combine(Path.GetTempPath(), "pqm-settings-" + Guid.NewGuid().ToString("N"));

    #endregion Private Fields

    #region Public Methods

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(
                path: directory,
                recursive: true);
        }
    }

    [Fact]
    public void GetPath_ConfiguredPath_IsUsed()
    {
        var rooted = Path.Combine(directory, "custom.json");

        Assert.Equal(rooted, SettingsService.GetPath(rooted));
        Assert.Equal(
            expected: Path.Combine(AppContext.BaseDirectory, "custom.json"),
            actual: SettingsService.GetPath("custom.json"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void GetPath_NothingConfigured_UsesTheFileNextToTheApp(string? configured)
    {
        Assert.Equal(
            expected: Path.Combine(AppContext.BaseDirectory, SettingsService.FileName),
            actual: SettingsService.GetPath(configured));
    }

    [Fact]
    public void Get_ChangingTheCopy_LeavesTheServiceUntouched()
    {
        var service = new SettingsService(GetFile());

        var copy = service.Get();
        copy.SlideTiebreaker = "Changed";

        Assert.Equal("Tiebreaker", service.Get().SlideTiebreaker);
    }

    [Fact]
    public void Get_CommentsAndTrailingCommas_AreAccepted()
    {
        var path = GetFile();
        File.WriteAllText(
            path: path,
            contents: """
            // edited by hand
            { "slideTiebreaker": "Tie-Break", }
            """);

        var settings = new SettingsService(path).Get();

        Assert.Equal("Tie-Break", settings.SlideTiebreaker);
    }

    [Fact]
    public void Get_EmptyFile_ReturnsDefaults()
    {
        var path = GetFile();
        File.WriteAllText(
            path: path,
            contents: "   ");

        Assert.Equal(new Settings(), new SettingsService(path).Get());
    }

    [Fact]
    public void Get_FileWithBlankValue_FallsBackToTheDefault()
    {
        var path = GetFile();
        File.WriteAllText(
            path: path,
            contents: """{ "SlideRoundFirst": "  ", "ShapeQuestion": "Frage" }""");

        var settings = new SettingsService(path).Get();

        Assert.Equal("RoundFirst", settings.SlideRoundFirst);
        Assert.Equal("Frage", settings.ShapeQuestion);
    }

    [Fact]
    public void Get_InvalidJson_ReturnsDefaults()
    {
        var path = GetFile();
        File.WriteAllText(
            path: path,
            contents: "{ not json");

        Assert.Equal(new Settings(), new SettingsService(path).Get());
    }

    [Fact]
    public void Get_MissingFile_ReturnsDefaults()
    {
        Assert.Equal(new Settings(), new SettingsService(GetFile()).Get());
    }

    [Fact]
    public async Task SaveAsync_BlankValues_AreStoredAsDefaults()
    {
        var path = GetFile();
        var service = new SettingsService(path);

        await service.SaveAsync(
            settings: new Settings { SlideGoodBye = " ", ShapePoints = "" },
            ct: TestContext.Current.CancellationToken);

        Assert.Equal("GoodBye", service.Get().SlideGoodBye);
        Assert.Equal("Points", new SettingsService(path).Get().ShapePoints);
    }

    [Fact]
    public async Task SaveAsync_ExistingFile_IsOverwrittenInPlace()
    {
        var path = GetFile();
        File.WriteAllText(
            path: path,
            contents: "{}");

        await new SettingsService(path).SaveAsync(
            settings: new Settings { SlideAllPodium = "Winner" },
            ct: TestContext.Current.CancellationToken);

        Assert.Contains("Winner", File.ReadAllText(path));
    }

    [Fact]
    public async Task SaveAsync_MissingFolder_IsCreated()
    {
        var path = Path.Combine(directory, "nested", SettingsService.FileName);

        await new SettingsService(path).SaveAsync(
            settings: new Settings(),
            ct: TestContext.Current.CancellationToken);

        Assert.True(File.Exists(path));
    }

    [Fact]
    public async Task SaveAsync_Values_AreTrimmedAndSurviveANewService()
    {
        var path = GetFile();

        await new SettingsService(path).SaveAsync(
            settings: new Settings { SlideTiebreaker = " Tie-Break ", ShapeTiebreakerAnswer = "Antwort" },
            ct: TestContext.Current.CancellationToken);

        var loaded = new SettingsService(path).Get();
        Assert.Equal("Tie-Break", loaded.SlideTiebreaker);
        Assert.Equal("Antwort", loaded.ShapeTiebreakerAnswer);
    }

    #endregion Public Methods

    #region Private Methods

    private string GetFile()
    {
        Directory.CreateDirectory(directory);

        return Path.Combine(directory, SettingsService.FileName);
    }

    #endregion Private Methods
}
