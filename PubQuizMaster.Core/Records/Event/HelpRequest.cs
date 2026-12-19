namespace PubQuizMaster.Core.Records.Event;

/// <summary>
/// A scorer station that calls the quizmaster. Lives in memory only, see ScorerService.
/// </summary>
public sealed record HelpRequest(
    string ScorerId,
    string Label,
    DateTime RequestedUtc);
