using System.Globalization;
using DocumentFormat.OpenXml;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Models;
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

    [Fact]
    public void FillPresentation_CustomSettings_UseTheirNames()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 1));
        var template = CreateTemplate()
            .Select(s => s.Name == "RoundFirst" ? s with { Name = "Winners" } : s)
            .ToArray();
        using var deck = SlideDeck.Create(template);

        var result = Fill(
            quiz: quiz,
            deck: deck,
            settings: new Settings { SlideRoundFirst = "Winners" });

        Assert.Equal("Alpha", SlideDeck.GetText(deck, "Winners", "Team3"));
        Assert.False(result.HasIssues);
    }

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
                "AllPlacings", "GoodBye", "AllPodium",
            ],
            actual: result.MissingSlides);
    }

    [Fact]
    public void FillPresentation_ExportedTwice_KeepsOneCopyPerTie()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round);
        using var deck = SlideDeck.Create(CreateTemplateWithTiebreaker());
        Question[] questions = [new() { Text = "How many?", Answer = "42" }];

        Fill(quiz, deck, ties: ties, tiebreakers: questions);
        Fill(quiz, deck, ties: ties, tiebreakers: questions);

        Assert.Single(SlideDeck.GetSlideNames(deck), n => n.StartsWith("Tiebreaker "));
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
    public void FillPresentation_FinalExportedTwice_KeepsOneCopyPerPlace()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck, mode: PresentationType.Final);
        Fill(quiz, deck, mode: PresentationType.Final);

        Assert.Equal(
            expected: ["AllPodium 3", "AllPodium 2", "AllPodium 1"],
            actual: SlideDeck.GetSlideNames(deck).Where(n => n.StartsWith("AllPodium ")));
    }

    [Fact]
    public void FillPresentation_FinalWithCustomTitles_UsesSettings()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(
            quiz: quiz,
            deck: deck,
            mode: PresentationType.Final,
            settings: new Settings
            {
                TitlePodiumFirst = "Winners",
                TitlePodiumSecond = "Runners-up",
                TitlePodiumThird = "Bronze",
            });

        Assert.Equal("Winners", SlideDeck.GetText(deck, "AllPodium 1", "Title"));
        Assert.Equal("Runners-up", SlideDeck.GetText(deck, "AllPodium 2", "Title"));
        Assert.Equal("Bronze", SlideDeck.GetText(deck, "AllPodium 3", "Title"));
    }

    [Fact]
    public void FillPresentation_FinalWithSharedFirstPlace_HidesSecondPlace()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        using var deck = SlideDeck.Create(CreateTemplate());

        Fill(quiz, deck, mode: PresentationType.Final);

        var names = SlideDeck.GetSlideNames(deck);

        Assert.DoesNotContain("AllPodium 2", names);
        Assert.True(SlideDeck.IsSlideVisible(deck, "AllPodium 3"));
        Assert.True(SlideDeck.IsSlideVisible(deck, "AllPodium 1"));
    }

    [Fact]
    public void FillPresentation_Final_FillsPodiumAndRemainingPlaces()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 1), ("Delta", 0));
        using var deck = SlideDeck.Create(CreateTemplate());

        var result = Fill(quiz, deck, mode: PresentationType.Final);

        Assert.Equal("Alpha", SlideDeck.GetText(deck, "AllPodium 1", "Team3"));
        Assert.Equal("Bravo", SlideDeck.GetText(deck, "AllPodium 2", "Team3"));
        Assert.Equal("Charlie", SlideDeck.GetText(deck, "AllPodium 3", "Team3"));
        Assert.Equal("Platz 1", SlideDeck.GetText(deck, "AllPodium 1", "Title"));
        Assert.Equal("Platz 2", SlideDeck.GetText(deck, "AllPodium 2", "Title"));
        Assert.Equal("Platz 3", SlideDeck.GetText(deck, "AllPodium 3", "Title"));
        Assert.Equal("3 Punkte", SlideDeck.GetText(deck, "AllPodium 1", "Points"));
        Assert.Equal("Delta", SlideDeck.GetText(deck, "AllPlacings", "Teams"));
        Assert.Equal(
            expected: ["AllPodium", "AllPodium 3", "AllPodium 2", "AllPodium 1", "GoodBye"],
            actual: SlideDeck.GetSlideNames(deck).Where(n => n.StartsWith("AllPodium") || n == "GoodBye"));
        Assert.False(SlideDeck.IsSlideVisible(deck, "AllPodium"));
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
        Assert.False(SlideDeck.IsSlideVisible(deck, "AllPodium"));
        Assert.DoesNotContain(SlideDeck.GetSlideNames(deck), n => n.StartsWith("AllPodium "));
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
    public void FillPresentation_TieOfTheFinal_GetsACopyBehindEachPlacementSlide()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1), ("Delta", 1));
        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Final);
        using var deck = SlideDeck.Create(CreateTemplateWithTiebreaker());
        Question[] questions = [new() { Text = "One?", Answer = "1" }, new() { Text = "Two?", Answer = "2" }, new() { Text = "Three?", Answer = "3" }];

        var result = Fill(quiz, deck, mode: PresentationType.Final, ties: ties, tiebreakers: questions);

        var names = SlideDeck.GetSlideNames(deck);

        // Round winners first, then the podium from third to first place (no second place, two teams share first)
        Assert.Equal("Tiebreaker 1", names[Array.IndexOf(names, "RoundFirst") + 1]);
        Assert.Equal("Tiebreaker 2", names[Array.IndexOf(names, "AllPodium 3") + 1]);
        Assert.Equal("Tiebreaker 3", names[Array.IndexOf(names, "AllPodium 1") + 1]);
        Assert.Equal("Two?", SlideDeck.GetText(deck, "Tiebreaker 2", "Question"));
        Assert.Equal(3, result.TiebreakersUsed);
    }

    [Fact]
    public void FillPresentation_TieWithoutQuestionLeft_WarnsAndSkips()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round);
        using var deck = SlideDeck.Create(CreateTemplateWithTiebreaker());

        var result = Fill(quiz, deck, ties: ties, tiebreakers: []);

        Assert.Contains(result.Warnings, w => w.Contains("Not enough tiebreaker questions"));
        Assert.Equal(0, result.TiebreakersUsed);
        Assert.DoesNotContain(SlideDeck.GetSlideNames(deck), n => n.StartsWith("Tiebreaker "));
    }

    [Fact]
    public void FillPresentation_TieWithoutTemplate_ReportsTheMissingSlide()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round);
        using var deck = SlideDeck.Create(CreateTemplate());

        var result = Fill(quiz, deck, ties: ties, tiebreakers: [new() { Text = "How many?", Answer = "42" }]);

        Assert.Contains("Tiebreaker", result.MissingSlides);
        Assert.Equal(0, result.TiebreakersUsed);
    }

    [Fact]
    public void FillPresentation_TieWithTiebreaker_FillsACopyAndHidesTheTemplate()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round);
        using var deck = SlideDeck.Create(CreateTemplateWithTiebreaker());

        var result = Fill(quiz, deck, ties: ties, tiebreakers: [new() { Text = "How many?", Answer = "42" }]);

        var names = SlideDeck.GetSlideNames(deck);

        Assert.Equal("Tiebreaker 1", names[Array.IndexOf(names, "RoundFirst") + 1]);
        Assert.Equal("How many?", SlideDeck.GetText(deck, "Tiebreaker 1", "Question"));
        Assert.Equal("42", SlideDeck.GetText(deck, "Tiebreaker 1", "Answer"));
        Assert.True(SlideDeck.IsSlideVisible(deck, "Tiebreaker 1"));
        Assert.False(SlideDeck.IsSlideVisible(deck, "Tiebreaker"));
        Assert.Equal(1, result.TiebreakersUsed);
        Assert.False(result.HasIssues);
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

    [Fact]
    public void GetTiebreakerStart_ContinuesBehindTheQuestionsOfEarlierRounds()
    {
        var quiz = CreateQuiz(("Alpha", 1));
        var first = quiz.Rounds[0];
        first.TiebreakerCount = 2;
        var second = AddRound(quiz, "Round 2", ("Alpha", 1));
        second.TiebreakerCount = 1;
        var third = AddRound(quiz, "Round 3", ("Alpha", 1));

        Assert.Equal(0, quiz.GetTiebreakerStart(first.Id));
        Assert.Equal(2, quiz.GetTiebreakerStart(second.Id));
        Assert.Equal(3, quiz.GetTiebreakerStart(third.Id));
    }

    [Fact]
    public void GetTies_FinalWithTiedPodium_ReturnsRoundAndPodiumTies()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1), ("Delta", 1));

        var ties = ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Final);

        Assert.Equal(
            expected: [(TieScope.Round, 1), (TieScope.Total, 3), (TieScope.Total, 1)],
            actual: ties.Select(t => (t.Scope, t.Rank)));
        Assert.Equal(["Charlie", "Delta"], ties[1].TeamNames);
    }

    [Fact]
    public void GetTies_NonCompetitiveTeamTiedWithRegularTeam_CountsAsTie()
    {
        var quiz = CreateQuiz(("Alpha", 2), ("Bravo", 2), ("Charlie", 1));
        quiz.ParticipatingTeams.Single(p => p.Team.Name == "Bravo").IsNonCompetitive = true;

        var tie = Assert.Single(ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round));

        Assert.Equal(["Alpha", "Bravo"], tie.TeamNames);
    }

    [Fact]
    public void GetTies_NoSharedScore_ReturnsNothing()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 1));

        Assert.Empty(ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Final));
    }

    [Fact]
    public void GetTies_OnlyNonCompetitiveTeamsTied_ReturnsNothing()
    {
        var quiz = CreateQuiz(("Alpha", 3), ("Bravo", 2), ("Charlie", 2));
        quiz.ParticipatingTeams.Single(p => p.Team.Name == "Bravo").IsNonCompetitive = true;
        quiz.ParticipatingTeams.Single(p => p.Team.Name == "Charlie").IsNonCompetitive = true;

        Assert.Empty(ExportService.GetTies(quiz, quiz.Rounds[0].Id, PresentationType.Round));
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
        string[] podium = ["Title", "Team1", "Team2", "Team3", "Team4", "Team5", "Points"];

        return
        [
            new SlideSpec("Answer1", ["Question", "Points"]),
            new SlideSpec("Answer2", ["Question", "Points"]),
            new SlideSpec("Answer3", ["Question", "Points"]),
            new SlideSpec("RoundPlaces", places),
            new SlideSpec("RoundFirst", winners),
            new SlideSpec("AllPlacings", places),
            new SlideSpec("AllPodium", podium),
            new SlideSpec("GoodBye", []),
        ];
    }

    /// <summary>A complete template plus the hidden tiebreaker slide.</summary>
    private static SlideSpec[] CreateTemplateWithTiebreaker()
    {
        return [.. CreateTemplate(), new SlideSpec("Tiebreaker", ["Question", "Answer"])];
    }

    private static PresentationResult Fill(Quiz quiz, Stream deck, Round? round = null,
        PresentationType mode = PresentationType.Round, Settings? settings = null, Tie[]? ties = null,
        Question[]? tiebreakers = null)
    {
        return ExportService.FillPresentation(
            quizNight: quiz,
            roundId: (round ?? quiz.Rounds[0]).Id,
            mode: mode,
            document: deck,
            settings: settings,
            ties: ties,
            tiebreakers: tiebreakers);
    }

    #endregion Private Methods
}
