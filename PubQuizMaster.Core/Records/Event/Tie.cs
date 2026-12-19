using PubQuizMaster.Core.Enums;

namespace PubQuizMaster.Core.Records.Event;

/// <summary>
/// Teams with the same score on a rank that is worth a tiebreaker: the winner of a round,
/// or place 1 to 3 of the night. A non-competitive team counts if a regular team is in the tie.
/// </summary>
public sealed record Tie(
    TieScope Scope,
    int Rank,
    string[] TeamNames);
