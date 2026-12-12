namespace PubQuizMaster.Services.Common;

public static class LikePattern
{
    #region Public Methods

    public static string Contains(string value)
    {
        // Backslash is the default escape character of PostgreSQL LIKE and ILIKE
        var escaped = value
            .Replace(
                oldValue: "\\",
                newValue: "\\\\")
            .Replace(
                oldValue: "%",
                newValue: "\\%")
            .Replace(
                oldValue: "_",
                newValue: "\\_");

        return $"%{escaped}%";
    }

    #endregion Public Methods
}
