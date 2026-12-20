using PubQuizMaster.Core.Enums;

namespace PubQuizMaster.Core.Records.Event;

/// <summary>
/// The cells (sheet x question) of a scorer station in the order of the scoring mode.
/// A position is the index of a cell in that order. GetCell needs at least one team and one question.
/// </summary>
public readonly record struct ScoringGrid(
    ScoringMode Mode,
    int TeamCount,
    int QuestionCount)
{
    #region Public Properties

    public int Count => TeamCount * QuestionCount;

    #endregion Public Properties

    #region Public Methods

    /// <summary>First position behind the given one whose cell is open, null if there is none.</summary>
    public int? FindOpen(int afterPosition, Func<int, int, bool> isOpenChecker)
    {
        var result = default(int?);

        for (var position = afterPosition + 1; result is null && position < Count; position++)
        {
            var (teamIndex, questionIndex) = GetCell(position);

            if (isOpenChecker(teamIndex, questionIndex))
            {
                result = position;
            }
        }

        return result;
    }

    public (int TeamIndex, int QuestionIndex) GetCell(int position)
    {
        return Mode == ScoringMode.ByQuestion
            ? (position % TeamCount, position / TeamCount)
            : (position / QuestionCount, position % QuestionCount);
    }

    public int GetPosition(int teamIndex, int questionIndex)
    {
        return Mode == ScoringMode.ByQuestion
            ? (questionIndex * TeamCount) + teamIndex
            : (teamIndex * QuestionCount) + questionIndex;
    }

    #endregion Public Methods
}
