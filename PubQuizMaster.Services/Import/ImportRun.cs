using Microsoft.EntityFrameworkCore;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Data;

namespace PubQuizMaster.Services.Import;

/// <summary>
/// State of one Excel import: quiz nights created or touched, the question and round counts
/// found in the file and the warnings collected so far.
/// </summary>
internal sealed class ImportRun(AppDbContext db, Dictionary<string, Quiz> quizLookup)
{
    #region Private Fields

    // First question and round count per night in the file, later rows must agree
    private readonly Dictionary<string, (int? Questions, int? Rounds)> fileCounts = [];

    private readonly HashSet<Guid> updatedQuizIds = [];

    #endregion Private Fields

    #region Public Properties

    public int QuizzesCreated { get; private set; }

    public int QuizzesUpdated => updatedQuizIds.Count;

    public List<string> Warnings { get; } = [];

    #endregion Public Properties

    #region Public Methods

    /// <summary>
    /// The first value per night in the file wins, the file overrides earlier imports.
    /// </summary>
    public void ApplyCounts(Quiz quiz, string quizKey, int? questions, int? rounds, int rowNumber)
    {
        if (questions == null && rounds == null)
        {
            return;
        }

        if (fileCounts.TryGetValue(quizKey, out var first))
        {
            if (questions != null && first.Questions != null && questions != first.Questions
                || rounds != null && first.Rounds != null && rounds != first.Rounds)
            {
                Warnings.Add($"Row {rowNumber}: Question or round count differs from an earlier row " +
                    $"of '{quiz.Title}' on {quiz.Date:dd.MM.yyyy}. The earlier value is kept.");
            }

            questions = first.Questions ?? questions;
            rounds = first.Rounds ?? rounds;
        }

        fileCounts[quizKey] = (questions, rounds);

        var isChanged = questions != null && quiz.ImportedQuestionCount != questions
            || rounds != null && quiz.ImportedRoundCount != rounds;

        if (!isChanged)
        {
            return;
        }

        quiz.ImportedQuestionCount = questions ?? quiz.ImportedQuestionCount;
        quiz.ImportedRoundCount = rounds ?? quiz.ImportedRoundCount;

        // Only existing nights count as updated, new ones are counted as created
        if (db.Entry(quiz).State != EntityState.Added)
        {
            updatedQuizIds.Add(quiz.Id);
        }
    }

    public Quiz GetOrCreateQuiz(string quizKey, string title, string? description, DateOnly date)
    {
        if (quizLookup.TryGetValue(quizKey, out var quiz))
        {
            if (description != null && string.IsNullOrEmpty(quiz.Description))
            {
                quiz.Description = description;
            }

            return quiz;
        }

        quiz = new Quiz
        {
            Title = title,
            Description = description,
            Date = date,
            Status = QuizStatus.Completed,
            IsLegacyImport = true
        };

        db.Quizzes.Add(quiz);
        quizLookup[quizKey] = quiz;
        QuizzesCreated++;

        return quiz;
    }

    #endregion Public Methods
}
