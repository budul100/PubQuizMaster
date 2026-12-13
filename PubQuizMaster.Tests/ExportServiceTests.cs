using System.Globalization;
using DocumentFormat.OpenXml;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models.Content;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Services.Event;
using PubQuizMaster.Tests.Commons;
using Xunit;
using Quiz = PubQuizMaster.Core.Models.Event.Quiz;
using Round = PubQuizMaster.Core.Models.Event.Round;

namespace PubQuizMaster.Tests;

public sealed class ExportServiceTests
    : Base
{
    #region Private Fields

    private const int QuestionCount = 3;
    private const string RoundName = "Round 1";

    #endregion Private Fields

    #region Public Methods

    [Theory]
    [InlineData(PresentationDocumentType.Presentation, ".pptx", PresentationDocumentType.Presentation)]
    [InlineData(PresentationDocumentType.Slideshow, ".ppsx", PresentationDocumentType.Slideshow)]
    [InlineData(PresentationDocumentType.Template, ".pptx", PresentationDocumentType.Presentation)]
    public void FillPresentation_DocumentType_DefinesFormat(PresentationDocumentType source, string extension,
        PresentationDocumentType expected)
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create(
            slides: CreateTemplate(),
            type: source);

        var result = Fill(quiz, deck);

        Assert.Equal(extension, result.Format.Extension);
        Assert.Equal(expected, SlideDeck.GetDocumentType(deck));
    }

    [Fact]
    public void FillPresentation_EmptyDeck_ReportsMissingSlides()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create([]);

        var result = Fill(quiz, deck, mode: PresentationType.Final);

        Assert.Equal(
            expected:
            [
                "Answer1", "Answer2", "Answer3", "RoundPlaces", "RoundFirst",
                "AllPlacings", "GoodBye", "AllThird", "AllSecond", "AllFirst",
            ],
            actual: result.MissingSlides);
    }

    [Fact]
    public void FillPresentation_FilledShape_KeepsRunFormatting()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.Equal(4200, SlideDeck.GetFontSize(deck, "RoundFirst", "Team3"));
    }

    [Fact]
    public void FillPresentation_FinalWithSharedFirstPlace_HidesSecondPlace()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck, mode: PresentationType.Final);

        Assert.False(SlideDeck.IsSlideVisible(deck, "AllSecond"));
        Assert.True(SlideDeck.IsSlideVisible(deck, "AllThird"));
    }

    [Fact]
    public void FillPresentation_Final_FillsPodiumAndRemainingPlaces()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 1), ("Delta", 0));
        using var deck = SlideDeck.Create(CreateTemplate());

        var result = Fill(quiz, deck, mode: PresentationType.Final);

        Assert.Equal("Alpha", SlideDeck.GetText(deck, "AllFirst", "Team3"));
        Assert.Equal("Bravo", SlideDeck.GetText(deck, "AllSecond", "Team3"));
        Assert.Equal("Charlie", SlideDeck.GetText(deck, "AllThird", "Team3"));
        Assert.Equal("Delta", SlideDeck.GetText(deck, "AllPlacings", "Teams"));
        Assert.True(SlideDeck.IsSlideVisible(deck, "GoodBye"));
        Assert.False(result.HasIssues);
    }

    [Fact]
    public void FillPresentation_FirstRound_HidesOverallSlides()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 2));
        using var deck = SlideDeck.Create(CreateTemplate());

        var result = Fill(quiz, deck);

        Assert.False(SlideDeck.IsSlideVisible(deck, "AllPlacings"));
        Assert.False(SlideDeck.IsSlideVisible(deck, "AllFirst"));
        Assert.False(SlideDeck.IsSlideVisible(deck, "GoodBye"));
        Assert.False(result.HasIssues);
    }

    [Fact]
    public void FillPresentation_MissingShape_IsReportedWithSlideName()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create([new SlideSpec("Answer1", [])]);

        var result = Fill(quiz, deck);

        Assert.Contains("Answer1/Points", result.MissingShapes);
    }

    [Fact]
    public void FillPresentation_MoreWinnersThanShapes_Warns()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 1), ("Charlie", 1));
        using var deck = SlideDeck.Create([new SlideSpec("RoundFirst", ["Team1", "Team2", "Points"])]);

        var result = Fill(quiz, deck);

        var warning = Assert.Single(result.Warnings);
        Assert.Contains("Charlie", warning);
        Assert.True(result.HasIssues);
    }

    [Fact]
    public void FillPresentation_NoMatchingSection_Throws()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create([new SlideSpec("Answer1", ["Points"], Section: "Round 2")]);

        var exception = Assert.Throws<InvalidOperationException>(() => Fill(quiz, deck));

        Assert.Contains(RoundName, exception.Message);
    }

    [Fact]
    public void FillPresentation_NonCompetitiveWinner_ShowsOwnScoreBehindName()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bar", 2));
        quiz.ParticipatingTeams[1].IsNonCompetitive = true;
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.Equal("Alpha", SlideDeck.GetText(deck, "RoundFirst", "Team2"));
        Assert.Equal("Bar (2 Punkte)", SlideDeck.GetText(deck, "RoundFirst", "Team3"));
        Assert.Equal("1 Punkt", SlideDeck.GetText(deck, "RoundFirst", "Points"));
    }

    [Fact]
    public void FillPresentation_OnlyWinners_HidesRoundPlaces()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.False(SlideDeck.IsSlideVisible(deck, "RoundPlaces"));
        Assert.True(SlideDeck.IsSlideVisible(deck, "RoundFirst"));
    }

    [Fact]
    public void FillPresentation_PartialPoints_UseGermanDecimalsRegardlessOfCulture()
    {
        var quiz = CreateQuiz(("Alpha", 0));
        quiz.Rounds[0].Answers[0].Value = new AnswerPoint { Points = 1.5m };
        using var deck = SlideDeck.Create(CreateTemplate());
        var previous = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Fill(quiz, deck);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Equal("1,5 Punkte", SlideDeck.GetText(deck, "RoundFirst", "Points"));
    }

    [Theory]
    [InlineData(0, "Keiner richtig")]
    [InlineData(1, "1× richtig")]
    [InlineData(2, "Alle richtig")]
    public void FillPresentation_QuestionSlide_ShowsNumberOfCorrectAnswers(int correct, string expected)
    {
        var quiz = CreateQuiz(
            ("Alpha", correct > 0 ? 1 : 0),
            ("Bravo", correct > 1 ? 1 : 0));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.Equal(expected, SlideDeck.GetText(deck, "Answer1", "Points"));
    }

    [Fact]
    public void FillPresentation_ReadOnlyStream_Throws()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = new MemoryStream(new byte[1], writable: false);

        Assert.Throws<ArgumentException>(() => Fill(quiz, deck));
    }

    [Fact]
    public void FillPresentation_RoundNotFinalized_Throws()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        quiz.Rounds[0].IsFinalized = false;
        using var deck = SlideDeck.Create(CreateTemplate());

        var exception = Assert.Throws<InvalidOperationException>(() => Fill(quiz, deck));

        Assert.Contains("not finalized", exception.Message);
    }

    [Fact]
    public void FillPresentation_RoundPlaces_ListsTeamsBehindTheWinner()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 3), ("Charlie", 0));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.Equal("2.\n3.", SlideDeck.GetText(deck, "RoundPlaces", "Positions"));
        Assert.Equal("Alpha\nCharlie", SlideDeck.GetText(deck, "RoundPlaces", "Teams"));
        Assert.Equal("1 Punkt\n0 Punkte", SlideDeck.GetText(deck, "RoundPlaces", "Points"));
        Assert.Equal("1,3 Punkte / Team", SlideDeck.GetText(deck, "RoundPlaces", "Average"));
    }

    [Fact]
    public void FillPresentation_SecondRound_AddsUpTheScores()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 1));
        var second = AddRound(quiz, "Round 2", ("Alpha", 0), ("Bravo", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck, round: second);

        Assert.True(SlideDeck.IsSlideVisible(deck, "AllPlacings"));
        Assert.Equal("Alpha\nBravo", SlideDeck.GetText(deck, "AllPlacings", "Teams"));
        Assert.Equal("3 Punkte\n2 Punkte", SlideDeck.GetText(deck, "AllPlacings", "Points"));
    }

    [Fact]
    public void FillPresentation_Sections_FillsOnlySlidesOfTheRound()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create(
        [
            new SlideSpec("Other", ["Question", "Points"], Section: "Round 2"),
            new SlideSpec("Own", ["Question", "Points"], Section: " round 1 "),
        ]);

        Fill(quiz, deck);

        Assert.Equal("Alle richtig", SlideDeck.GetText(deck, "Own", "Points"));
        Assert.Equal("Template", SlideDeck.GetText(deck, "Other", "Points"));
    }

    [Fact]
    public void FillPresentation_SingleWinner_IsCentered()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 2));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck);

        Assert.Equal("Bravo", SlideDeck.GetText(deck, "RoundFirst", "Team3"));
        Assert.Equal("2 Punkte", SlideDeck.GetText(deck, "RoundFirst", "Points"));
        Assert.True(SlideDeck.IsShapeVisible(deck, "RoundFirst", "Team3"));
        Assert.False(SlideDeck.IsShapeVisible(deck, "RoundFirst", "Team1"));
        Assert.False(SlideDeck.IsShapeVisible(deck, "RoundFirst", "Team5"));
    }

    [Fact]
    public void FillPresentation_UnknownRound_Throws()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Assert.Throws<InvalidOperationException>(() => ExportService.FillPresentation(
            quizNight: quiz,
            roundId: Guid.NewGuid(),
            mode: PresentationType.Round,
            document: deck));
    }

    [Fact]
    public void FillPresentation_UnnamedQuestionSlides_AreFilledInDeckOrder()
    {
        var quiz = CreateQuiz(("Alpha", 1), ("Bravo", 2));
        using var deck = SlideDeck.Create(
        [
            new SlideSpec("First", ["Question", "Points"]),
            new SlideSpec("Second", ["Question", "Points"]),
        ]);

        var result = Fill(quiz, deck);

        Assert.Equal("Alle richtig", SlideDeck.GetText(deck, "First", "Points"));
        Assert.Equal("1× richtig", SlideDeck.GetText(deck, "Second", "Points"));
        Assert.Contains("Answer3", result.MissingSlides);
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>Adds a finalized round, each team answers the given number of questions correctly.</summary>
    private static Round AddRound(Quiz quiz, string name, params (string Team, int Correct)[] scores)
    {
        var round = new Round
        {
            CreatedAt = DateTime.UnixEpoch.AddHours(quiz.Rounds.Count),
            IsFinalized = true,
            Length = QuestionCount,
            Name = name,
        };

        foreach (var (team, correct) in scores)
        {
            var teamId = quiz.ParticipatingTeams.Single(p => p.Team.Name == team).TeamId;

            round.Answers.AddRange(Enumerable.Range(0, QuestionCount).Select(i => new Answer
            {
                QuestionIndex = i,
                TeamId = teamId,
                Value = new AnswerBool { Correct = i < correct },
            }));
        }

        quiz.Rounds.Add(round);

        return round;
    }

    private static Quiz CreateQuiz(params (string Team, int Correct)[] scores)
    {
        var quiz = new Quiz();

        foreach (var (name, _) in scores)
        {
            var team = new Team { Name = name };
            quiz.ParticipatingTeams.Add(new Participant { Team = team, TeamId = team.Id });
        }

        AddRound(quiz, RoundName, scores);

        return quiz;
    }

    /// <summary>A complete template with every slide and shape the export knows.</summary>
    private static SlideSpec[] CreateTemplate()
    {
        string[] places = ["Positions", "Teams", "Points", "Average"];
        string[] winners = ["Team1", "Team2", "Team3", "Team4", "Team5", "Points"];

        return
        [
            new SlideSpec("Answer1", ["Question", "Points"]),
            new SlideSpec("Answer2", ["Question", "Points"]),
            new SlideSpec("Answer3", ["Question", "Points"]),
            new SlideSpec("RoundPlaces", places),
            new SlideSpec("RoundFirst", winners),
            new SlideSpec("AllPlacings", places),
            new SlideSpec("AllThird", winners),
            new SlideSpec("AllSecond", winners),
            new SlideSpec("AllFirst", winners),
            new SlideSpec("GoodBye", []),
        ];
    }

    private static PresentationResult Fill(Quiz quiz, Stream deck, Round? round = null,
        PresentationType mode = PresentationType.Round)
    {
        return ExportService.FillPresentation(
            quizNight: quiz,
            roundId: (round ?? quiz.Rounds[0]).Id,
            mode: mode,
            document: deck);
    }

    #endregion Private Methods
}
