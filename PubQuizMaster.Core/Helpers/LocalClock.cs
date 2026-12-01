namespace PubQuizMaster.Core.Helpers;

/// <summary>
/// Wall clock of the quiz venue. The server usually runs on UTC, so <see cref="DateTime.Today"/>
/// would switch to the next day at the wrong hour (the evening of a quiz night ends after UTC midnight).
/// </summary>
public static class LocalClock
{
    #region Private Fields

    private const string TimeZoneId = "Europe/Berlin";

    private static readonly TimeZoneInfo timeZone = FindTimeZone();

    #endregion Private Fields

    #region Public Properties

    /// <summary>Today's date at the venue.</summary>
    public static DateOnly Today
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTime.UtcNow, timeZone));

    #endregion Public Properties

    #region Private Methods

    private static TimeZoneInfo FindTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            // Images without tzdata, UTC is the best remaining guess
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    #endregion Private Methods
}
