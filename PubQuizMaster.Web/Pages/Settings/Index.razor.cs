using PubQuizMaster.Core.Models;

namespace PubQuizMaster.Web.Pages.AppSettings;

public sealed partial class Index
{
    #region Private Fields

    private DateTime? savedAt;
    private string? saveError;
    private bool saving;
    private Settings? settings;

    #endregion Private Fields

    #region Protected Methods

    protected override void OnInitialized()
    {
        settings = SettingsService.Get();
    }

    #endregion Protected Methods

    #region Private Methods

    /// <summary>Fills the form with the defaults, they only apply once saved.</summary>
    private void ResetDefaults()
    {
        settings = new Settings();
        savedAt = null;
        saveError = null;
    }

    private async Task SaveAsync()
    {
        if (settings == null)
        {
            return;
        }

        saving = true;
        saveError = null;
        savedAt = null;

        try
        {
            await SettingsService.SaveAsync(settings);

            // Shows what is stored: blank fields are back at their defaults
            settings = SettingsService.Get();
            savedAt = DateTime.Now;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            saveError = $"The settings file could not be written: {ex.Message}";
        }
        finally
        {
            saving = false;
        }
    }

    #endregion Private Methods
}
