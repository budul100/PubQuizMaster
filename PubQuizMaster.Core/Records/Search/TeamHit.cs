namespace PubQuizMaster.Core.Records.Search;

/// <summary>A team found by the global search, with its completed quiz nights.</summary>
public sealed record TeamHit(
    Guid Id,
    string Name,
    bool IsNonCompetitive,
    int QuizCount,
    DateOnly? LastPlayed);
