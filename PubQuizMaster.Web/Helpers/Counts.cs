namespace PubQuizMaster.Web.Helpers;

public static class Counts
{
    #region Public Methods

    /// <summary>Count with its noun, e.g. "1 team" or "3 teams". The plural only appends an s.</summary>
    public static string Format(int count, string noun) => count == 1
        ? $"1 {noun}"
        : $"{count} {noun}s";

    #endregion Public Methods
}
