namespace PubQuizMaster.Web.Helpers;

/// <summary>
/// Languages of the scorer page. The order is the column order of the texts in ScorerTexts,
/// the first one is the fallback.
/// </summary>
public static class ScorerLanguages
{
    #region Public Fields

    /// <summary>Language codes as the browser reports them (the part before the region).</summary>
    public static readonly string[] Codes = ["en", "de"];

    /// <summary>Names of the languages in the language itself, same order as the codes.</summary>
    public static readonly string[] Names = ["English", "Deutsch"];

    #endregion Public Fields
}
