using System.Text;
using System.Text.Json;
using PubQuizMaster.Core.Records.Import;
using PubQuizMaster.Services.Event;
using PubQuizMaster.Services.Import;
using PubQuizMaster.Tests.Commons;
using Xunit;

namespace PubQuizMaster.Tests;

public sealed class ContentReaderTests
    : Base
{
    #region Public Methods

    [Fact]
    public async Task ReadAsync_CommentsTrailingCommasAndAnyCasing_AreAccepted()
    {
        var import = await ReadAsync(
            """
            // exported by hand
            { "TITLE": "Quiz", "Rounds": [ { "Position": 1, "Questions": [ { "Position": 1 }, ] }, ], }
            """);

        Assert.Equal("Quiz", import.Title);
        Assert.Single(import.Rounds);
    }

    [Fact]
    public async Task ReadAsync_DuplicateQuestionPosition_Throws()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(
            """{ "rounds": [ { "position": 1, "questions": [ { "position": 4 }, { "position": 4 } ] } ] }"""));

        Assert.Contains("question position 4", exception.Message);
    }

    [Fact]
    public async Task ReadAsync_DuplicateRoundPosition_Throws()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(
            """
            { "rounds": [
              { "position": 1, "questions": [ { "position": 1 } ] },
              { "position": 1, "questions": [ { "position": 1 } ] }
            ] }
            """));

        Assert.Contains("Round position 1", exception.Message);
    }

    [Theory]
    [InlineData("not json", "not a valid quiz export")]
    [InlineData("""{ "date": "13.12.2026", "rounds": [] }""", "not a valid quiz export")]
    [InlineData("null", "empty")]
    [InlineData("{}", "no rounds")]
    [InlineData("""{ "rounds": [] }""", "no rounds")]
    [InlineData("""{ "rounds": [ { "position": 1 } ] }""", "has 0 questions")]
    [InlineData("""{ "rounds": [ null ] }""", "no rounds")]
    [InlineData("""{ "rounds": [ { "position": 1, "questions": [ null ] } ] }""", "has 0 questions")]
    public async Task ReadAsync_InvalidFile_Throws(string json, string expected)
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(json));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_MissingProperties_BecomeEmpty()
    {
        var import = await ReadAsync("""{ "rounds": [ { "position": 1, "questions": [ { "position": 1 } ] } ] }""");

        Assert.Equal(string.Empty, import.Title);
        Assert.Null(import.Date);
        Assert.Equal(string.Empty, import.Rounds[0].Questions[0].Answer);
    }

    [Fact]
    public async Task ReadAsync_NullEntries_AreSkipped()
    {
        var import = await ReadAsync(
            """{ "rounds": [ null, { "position": 1, "questions": [ null, { "position": 1 } ] } ] }""");

        Assert.Single(Assert.Single(import.Rounds).Questions);
    }

    [Fact]
    public async Task ReadAsync_OnlyTiebreakerRound_Throws()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadAsync(
            """{ "rounds": [ { "position": 1, "isTiebreaker": true, "questions": [ { "position": 1 } ] } ] }"""));

        Assert.Contains("no rounds to play", exception.Message);
    }

    [Theory]
    [InlineData(QuizService.MaxQuestionCount, true)]
    [InlineData(QuizService.MaxQuestionCount + 1, false)]
    public async Task ReadAsync_QuestionCount_IsLimited(int count, bool isValid)
    {
        var questions = string.Join(",", Enumerable.Range(1, count).Select(i => $$"""{ "position": {{i}} }"""));
        var json = $$"""{ "rounds": [ { "position": 1, "questions": [ {{questions}} ] } ] }""";

        var exception = await Record.ExceptionAsync(() => ReadAsync(json));

        Assert.Equal(isValid, exception is null);
    }

    [Fact]
    public async Task ReadAsync_QuestionFieldNamesOfTheEditor_AreAccepted()
    {
        var import = await ReadAsync(
            """
            { "rounds": [ { "position": 1, "questions": [
              { "position": 1, "question": " Gauge? ", "questionDescription": "In mm", "answer": "1435", "answerDescription": "Standard" }
            ] } ] }
            """);

        var question = Assert.Single(Assert.Single(import.Rounds).Questions);
        Assert.Equal(
            expected: ("Gauge?", "In mm", "1435", "Standard"),
            actual: (question.Text, question.Description, question.Answer, question.AnswerDescription));
    }

    [Fact]
    public async Task ReadAsync_QuestionsOfTheEditor_AreStoredUnderTheOldNames()
    {
        var import = await ReadAsync(
            """{ "rounds": [ { "position": 1, "questions": [ { "position": 1, "question": "Gauge?" } ] } ] }""");

        var json = JsonSerializer.Serialize(import.ToContent());
        var restored = JsonSerializer.Deserialize<PubQuizMaster.Core.Models.Content.Quiz>(json);

        Assert.Contains("\"Text\":\"Gauge?\"", json);
        Assert.DoesNotContain("\"question\"", json);
        Assert.Equal("Gauge?", restored!.Rounds[0].Questions[0].Text);
    }

    [Fact]
    public async Task ReadAsync_Strings_AreTrimmed()
    {
        var import = await ReadAsync(
            """
            { "title": "  Quiz ", "rounds": [ { "position": 1, "questions": [
              { "position": 1, "category": " A ", "text": " B ", "description": " C ", "answer": " D " }
            ] } ] }
            """);

        var question = import.Rounds[0].Questions[0];
        Assert.Equal("Quiz", import.Title);
        Assert.Equal(
            expected: ("A", "B", "C", "D"),
            actual: (question.Category, question.Text, question.Description, question.Answer));
    }

    [Fact]
    public async Task ReadAsync_TiebreakerRound_IsKeptApartFromThePlayableRounds()
    {
        var import = await ReadAsync(
            """
            { "rounds": [
              { "position": 1, "isTiebreaker": false, "questions": [ { "position": 1, "question": "Gauge?" } ] },
              { "position": 2, "isTiebreaker": true, "questions": [
                { "position": 2, "question": "Second", "answer": "7" },
                { "position": 1, "question": "First", "answer": "42" }
              ] }
            ] }
            """);

        var content = import.ToContent();

        Assert.Equal([1], content.GetPlayableRounds().Select(r => r.Position));
        Assert.Equal(["First", "Second"], content.GetTiebreakers().Select(q => q.Text));
    }

    [Fact]
    public async Task ReadAsync_UnorderedPositions_SortsRoundsAndQuestions()
    {
        var import = await ReadAsync(
            """
            { "rounds": [
              { "position": 2, "questions": [ { "position": 1 } ] },
              { "position": 1, "questions": [ { "position": 2 }, { "position": 1 } ] }
            ] }
            """);

        Assert.Equal([1, 2], import.Rounds.Select(r => r.Position));
        Assert.Equal([1, 2], import.Rounds[0].Questions.Select(q => q.Position));
    }

    [Fact]
    public async Task ReadAsync_ValidExport_ReturnsTitleDateAndRounds()
    {
        var import = await ReadAsync(
            """
            {
              "title": "Pub Quiz",
              "date": "2026-12-13",
              "rounds": [ { "position": 1, "questions": [
                { "position": 1, "category": "Rail", "text": "Gauge?", "description": "In mm", "answer": "1435" }
              ] } ]
            }
            """);

        Assert.Equal("Pub Quiz", import.Title);
        Assert.Equal(new DateOnly(2026, 12, 13), import.Date);
        var question = Assert.Single(Assert.Single(import.Rounds).Questions);
        Assert.Equal(
            expected: ("Rail", "Gauge?", "In mm", "1435"),
            actual: (question.Category, question.Text, question.Description, question.Answer));
    }

    #endregion Public Methods

    #region Private Methods

    private static async Task<QuizImport> ReadAsync(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));

        return await ContentReader.ReadAsync(
            stream: stream,
            ct: Token);
    }

    #endregion Private Methods
}
