using DocumentFormat.OpenXml.Packaging;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Services.Common;
using PubQuizMaster.Services.Event;
using Question = PubQuizMaster.Core.Models.Content.Question;

namespace PubQuizMaster.Web.Helpers;

/// <summary>
/// Fills an uploaded presentation with the round results and hands it back to the browser.
/// Scoped, so IJSRuntime and ToastService belong to the calling circuit.
/// </summary>
public sealed class DownloadService(IConfiguration configuration, IJSRuntime js,
    ILogger<DownloadService> logger, SettingsService settingsService, ToastService toastService)
{
    #region Private Fields

    private const string AdjustedSuffix = "_adjusted";
    private const long DefaultMaxFileSizeMb = 50;
    private const string MaxFileSizeKey = "Export:MaxFileSizeMb";

    private static readonly char[] invalidFileNameChars = ['\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    #endregion Private Fields

    #region Public Methods

    /// <summary>
    /// Fills the source presentation with the results of the round and hands it to the browser.
    /// The ties are the ones to resolve with a tiebreaker question, taken from ExportService.GetTies.
    /// Returns the result of the export, null if there is none (the reason is shown as a toast).
    /// </summary>
    public async Task<PresentationResult?> DownloadAsync(Quiz quiz, Guid roundId, string sourceName,
        byte[] source, Tie[] ties, CancellationToken ct = default)
    {
        var round = quiz.Rounds.FirstOrDefault(r => r.Id == roundId);

        if (round == null)
        {
            toastService.ShowError("Round not found.");
            return null;
        }

        var mode = round.IsFinal ? PresentationType.Final : PresentationType.Round;

        // The rounds before this one have used their share of the tiebreaker questions
        var tiebreakers = quiz.Content?.GetTiebreakers()
            .Skip(quiz.GetTiebreakerStart(round.Id))
            .ToArray() ?? [];

        return await DownloadCoreAsync(
            quiz: quiz,
            round: round,
            mode: mode,
            sourceName: sourceName,
            source: source,
            ties: ties,
            tiebreakers: tiebreakers,
            ct: ct);
    }

    /// <summary>
    /// Reads the uploaded presentation into memory. The browser file is only readable while its input
    /// exists, so this happens before the user is asked anything. Null if the file is too large or unreadable.
    /// </summary>
    public async Task<byte[]?> ReadAsync(IBrowserFile sourceFile, CancellationToken ct = default)
    {
        var maxFileSize = GetMaxFileSize();
        if (sourceFile.Size > maxFileSize)
        {
            toastService.ShowError($"'{sourceFile.Name}' exceeds the limit of {maxFileSize / 1024 / 1024} MB.");
            return null;
        }

        try
        {
            using var buffer = new MemoryStream();
            await using var upload = sourceFile.OpenReadStream(maxFileSize, ct);
            await upload.CopyToAsync(buffer, ct);

            return buffer.ToArray();
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or JSDisconnectedException)
        {
            logger.LogWarning(ex, "'{FileName}' could not be read.", sourceFile.Name);
            toastService.ShowError($"'{sourceFile.Name}' could not be read.");
            return null;
        }
    }

    #endregion Public Methods

    #region Private Methods

    private static string CreateFileName(string sourceFileName, string extension)
    {
        var baseName = Path.GetFileNameWithoutExtension(sourceFileName);
        if (!baseName.EndsWith(AdjustedSuffix, StringComparison.OrdinalIgnoreCase))
        {
            baseName += AdjustedSuffix;
        }

        var cleanName = SanitizeFileNamePart(baseName);
        return $"{cleanName}{extension}";
    }

    private static string FormatIssues(PresentationResult result)
    {
        var parts = new List<string>();

        if (result.MissingSlides.Length > 0)
        {
            parts.Add($"Missing slides: {string.Join(", ", result.MissingSlides)}");
        }

        if (result.MissingShapes.Length > 0)
        {
            parts.Add($"Missing shapes: {string.Join(", ", result.MissingShapes)}");
        }

        parts.AddRange(result.Warnings);

        return "The template is incomplete, these parts were skipped. " + string.Join(" · ", parts);
    }

    private static string SanitizeFileNamePart(string value)
    {
        var chars = value.Trim()
            .Select(c => char.IsWhiteSpace(c) || char.IsControl(c) || invalidFileNameChars.Contains(c) ? '_' : c)
            .ToArray();

        var result = new string(chars);
        return string.IsNullOrEmpty(result) ? "Presentation" : result;
    }

    private async Task<PresentationResult?> DownloadCoreAsync(Quiz quiz, Round round, PresentationType mode,
        string sourceName, byte[] source, Tie[] ties, Question[] tiebreakers, CancellationToken ct)
    {
        try
        {
            using var document = new MemoryStream();
            await document.WriteAsync(source, ct);

            var result = ExportService.FillPresentation(
                quizNight: quiz,
                roundId: round.Id,
                mode: mode,
                document: document,
                settings: settingsService.Get(),
                ties: ties,
                tiebreakers: tiebreakers);

            var fileName = CreateFileName(sourceName, result.Format.Extension);

            // Hand the filled stream over directly instead of copying it once more (S8).
            // InvokeVoidAsync returns only after the browser has read the stream,
            // so disposing the document afterwards is safe.
            document.Position = 0;
            using var streamReference = new DotNetStreamReference(document, leaveOpen: true);
            await js.InvokeVoidAsync("downloadFileFromStream", ct, fileName, result.Format.ContentType, streamReference);

            toastService.ShowSuccess($"Presentation '{fileName}' downloaded.");

            if (result.HasIssues)
            {
                var message = FormatIssues(result);
                logger.LogWarning("Presentation export for round {RoundId}: {Issues}", round.Id, message);
                toastService.ShowError(message);
            }

            return result;
        }
        catch (OperationCanceledException)
        {
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException ex)
        {
            logger.LogError(ex, "Browser download failed for round {RoundId}.", round.Id);
            toastService.ShowError("Download failed in the browser. Please reload the page (Ctrl+F5).");
        }
        catch (Exception ex) when (ex is FileFormatException or InvalidDataException or OpenXmlPackageException)
        {
            logger.LogWarning(ex, "'{FileName}' is not a valid presentation.", sourceName);
            toastService.ShowError($"'{sourceName}' is not a valid PowerPoint file.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Presentation export failed for round {RoundId}.", round.Id);
            toastService.ShowError($"Export failed: {ex.Message}");
        }

        return null;
    }

    private long GetMaxFileSize()
    {
        var megabytes = configuration.GetValue(MaxFileSizeKey, DefaultMaxFileSizeMb);
        return megabytes * 1024 * 1024;
    }

    #endregion Private Methods
}
