namespace PubQuizMaster.Core.Records.Event;

public sealed record ScorerRequest(
    string ScorerId,
    string Label,
    List<Guid> TeamIds);
