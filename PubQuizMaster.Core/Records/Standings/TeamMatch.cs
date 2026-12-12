using PubQuizMaster.Core.Models.Standings;

namespace PubQuizMaster.Core.Records.Standings;

public sealed record TeamMatch(
    Team Team,
    double Similarity);
