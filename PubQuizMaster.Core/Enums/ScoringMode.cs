namespace PubQuizMaster.Core.Enums;

/// <summary>Order in which a scorer goes through the cells of the answer sheets.</summary>
public enum ScoringMode
{
    /// <summary>Question by question, every sheet before the next question.</summary>
    ByQuestion,

    /// <summary>Sheet by sheet, every question before the next sheet.</summary>
    ByTeam,
}
