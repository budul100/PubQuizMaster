using System.Text.Json;
using PubQuizMaster.Core.Models;

namespace PubQuizMaster.Services.Common;

/// <summary>
/// Holds the app settings and keeps them in the override file next to the app.
/// Singleton: the file is read once, saving replaces the values for every circuit.
/// A missing or unreadable file means defaults.
/// </summary>
public sealed class SettingsService(string path)
{
    #region Public Fields

    public const string FileName = "settings.override.json";

    #endregion Public Fields

    #region Private Fields

    private static readonly JsonSerializerOptions jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    private readonly Lock gate = new();

    private Settings? current;

    #endregion Private Fields

    #region Public Methods

    /// <summary>Configured path (relative ones count from the app folder), default is the file next to the app.</summary>
    public static string GetPath(string? configured)
    {
        var result = string.IsNullOrWhiteSpace(configured)
            ? FileName
            : configured;

        return Path.IsPathRooted(result)
            ? result
            : Path.Combine(AppContext.BaseDirectory, result);
    }

    /// <summary>Copy of the current settings, safe to edit.</summary>
    public Settings Get()
    {
        lock (gate)
        {
            current ??= Load();
            return current with { };
        }
    }

    public async Task SaveAsync(Settings settings, CancellationToken ct = default)
    {
        var normalized = Normalize(settings with { });
        var json = JsonSerializer.Serialize(normalized, jsonOptions);

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Written in place: the file may be a single-file bind mount that cannot be replaced
        await File.WriteAllTextAsync(path, json, ct);

        lock (gate)
        {
            current = normalized;
        }
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>Blank texts fall back to the default of the setting.</summary>
    private static Settings Normalize(Settings settings)
    {
        var defaults = new Settings();

        var properties = typeof(Settings)
            .GetProperties()
            .Where(p => p.PropertyType == typeof(string) && p.CanRead && p.CanWrite);

        foreach (var property in properties)
        {
            var value = (property.GetValue(settings) as string)?.Trim();

            property.SetValue(
                obj: settings,
                value: string.IsNullOrEmpty(value)
                    ? property.GetValue(defaults)
                    : value);
        }

        return settings;
    }

    private Settings Load()
    {
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);

                if (!string.IsNullOrWhiteSpace(json)
                    && JsonSerializer.Deserialize<Settings>(json, jsonOptions) is { } settings)
                {
                    return Normalize(settings);
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            // An unreadable file must not stop the app, the defaults apply until the next save
        }

        return new Settings();
    }

    #endregion Private Methods
}
