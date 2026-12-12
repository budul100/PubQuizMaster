using PubQuizMaster.Core.Enums;

namespace PubQuizMaster.Core.Records.Search;

/// <summary>A quiz night found by the global search.</summary>
public sealed record QuizHit(
    Guid Id,
    string Title,
    DateOnly Date,
    string? Description,
    QuizStatus Status,
    bool IsLegacyImport,
    int TeamCount);
