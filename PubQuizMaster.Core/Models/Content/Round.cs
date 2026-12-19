namespace PubQuizMaster.Core.Models.Content;

/// <summary>
/// One round of the imported questions. A live round refers to it by its position.
/// </summary>
public sealed class Round
{
    #region Public Properties

    /// <summary>
    /// Estimation questions that decide ties. Not a round to play: the questions are shown one by one
    /// when the placement of two or more teams is tied.
    /// </summary>
    public bool IsTiebreaker { get; set; }

    public int Position { get; set; }

    // Sorted by position after import, so the list index equals Answer.QuestionIndex
    public List<Question> Questions { get; set; } = [];

    #endregion Public Properties

    #region Public Methods

    /// <summary>Question for a 0-based question index, null if the round has fewer questions.</summary>
    public Question? GetQuestion(int questionIndex)
    {
        return questionIndex >= 0 && questionIndex < Questions.Count
            ? Questions[questionIndex]
            : null;
    }

    #endregion Public Methods
}
