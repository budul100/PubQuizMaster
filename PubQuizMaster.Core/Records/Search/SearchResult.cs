namespace PubQuizMaster.Core.Records.Search;

/// <summary>Limited hits per group, the counts are the totals.</summary>
public sealed record SearchResult(
    QuizHit[] Quizzes,
    int QuizCount,
    TeamHit[] Teams,
    int TeamCount);
