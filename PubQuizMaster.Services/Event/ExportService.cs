using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using PubQuizMaster.Core.Enums;
using PubQuizMaster.Core.Extensions;
using PubQuizMaster.Core.Models;
using PubQuizMaster.Core.Models.Event;
using PubQuizMaster.Core.Models.Standings;
using PubQuizMaster.Core.Records.Event;
using PubQuizMaster.Core.Records.Standings;
using Drawing = DocumentFormat.OpenXml.Drawing;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;
using Question = PubQuizMaster.Core.Models.Content.Question;
using TeamScore = (PubQuizMaster.Core.Models.Standings.Team Team, decimal Score, bool IsNonCompetitive);

namespace PubQuizMaster.Services.Event;

public static class ExportService
{
    #region Private Fields

    private const string ContentTypePresentation = "application/vnd.openxmlformats-officedocument.presentationml.presentation";
    private const string ContentTypeSlideshow = "application/vnd.openxmlformats-officedocument.presentationml.slideshow";

    // Separates the template name from the number in the name of a tiebreaker copy
    private const string CopyNameSeparator = " ";

    private const string SlidePrefixMarker = "#";

    // The podium is revealed from third to first place
    private static readonly int[] podiumRanks = [3, 2, 1];

    // Slide texts are German, numbers must match regardless of the server culture
    private static readonly CultureInfo slideCulture = CultureInfo.GetCultureInfo("de-DE");

    #endregion Private Fields

    #region Public Methods

    /// <summary>
    /// Fills the results of the given round into an existing presentation (pptx, ppsx or potx).
    /// The document is modified in place, the stream must be seekable and writable.
    /// Slides and shapes the template lacks are skipped and reported in the result, the export still succeeds.
    /// Settings name the slides and shapes, null means the defaults. Ties are the ties to resolve (see GetTies),
    /// each gets a copy of the tiebreaker slide with the next of the tiebreakers. Ties without a question left
    /// are skipped with a warning, the result tells how many questions were used.
    /// </summary>
    public static PresentationResult FillPresentation(Quiz quizNight, Guid roundId,
        PresentationType mode, Stream document, Settings? settings = null, Tie[]? ties = null,
        Question[]? tiebreakers = null)
    {
        settings ??= new Settings();

        if (!document.CanSeek || !document.CanWrite)
        {
            throw new ArgumentException(
                message: "The document stream must be seekable and writable.",
                paramName: nameof(document));
        }

        var rounds = quizNight.Rounds.OrderBy(r => r.CreatedAt).ToArray();

        var round = rounds.FirstOrDefault(r => r.Id == roundId)
            ?? throw new InvalidOperationException("Round not found.");

        if (!round.IsFinalized)
        {
            throw new InvalidOperationException($"Round '{round.Name}' is not finalized yet.");
        }

        var isFinalRound = mode == PresentationType.Final;

        document.Position = 0;

        using var doc = PresentationDocument.Open(document, isEditable: true);

        var format = PrepareDocumentType(doc);

        var presoPart = doc.PresentationPart
            ?? throw new InvalidOperationException("Presentation has no presentation part.");

        var slides = GetRoundSlides(
            presoPart: presoPart,
            name: round.Name);

        var issues = new IssueService();

        // Copies of an earlier export of this round go first, then the templates are the only such slides
        slides = RemoveCopies(
            presoPart: presoPart,
            slides: slides,
            templateName: settings.SlideTiebreaker);

        slides = RemoveCopies(
            presoPart: presoPart,
            slides: slides,
            templateName: settings.SlideAllPodium);

        // The template may sit in the round section or anywhere else in the deck
        var tiebreakerSlide = FindSlide(
                slides: slides,
                name: settings.SlideTiebreaker)
            ?? FindSlide(
                slides: [.. presoPart.SlideParts],
                name: settings.SlideTiebreaker);

        var roundTeamIds = round.GetTeamIds();

        // 1. Calculate scores and rankings for current round
        var roundScores = GetRoundScores(
            quizNight: quizNight,
            round: round);

        var roundRanks = CalculateRanks(roundScores);

        // 2. Calculate cumulative overall scores up to this round
        var completedRounds = rounds
            .TakeWhile(r => r.Id != roundId)
            .Append(round).ToArray();

        var totalScores = GetTotalScores(
            quizNight: quizNight,
            completedRounds: completedRounds);

        var totalRanks = CalculateRanks(totalScores);

        var isFirstRound = rounds[0].Id == round.Id;

        // 3. Question slides: "x correct" counts against the round teams, not the recorded rows.
        //    Explicit slide names win, otherwise the questions map to the Question slides in deck order.
        var questionSlides = GetQuestionSlides(
            slides: [.. slides.Where(sp => sp != tiebreakerSlide)],
            settings: settings);

        for (var qi = 0; qi < round.Length; qi++)
        {
            var slideName = $"{settings.SlideAnswerPrefix}{qi + 1}";
            var slidePart = FindSlide(slides, slideName)
                ?? (qi < questionSlides.Length ? questionSlides[qi] : null);

            if (slidePart == null)
            {
                issues.AddMissingSlide(slideName);
                continue;
            }

            var questionAnswers = round.Answers.Where(a => a.QuestionIndex == qi).ToArray();
            var correctCount = questionAnswers.Count(a => a.Value.GetScore() > 0);
            var totalCount = roundTeamIds.Length;

            var pointsText = FormatQuestionCorrectText(
                correct: correctCount,
                total: totalCount);

            SetShapeVisibility(
                sp: slidePart,
                prefix: settings.ShapePoints,
                visible: true);

            SetShapeText(
                sp: slidePart,
                slideName: slideName,
                shapeName: settings.ShapePoints,
                text: pointsText,
                issues: issues);
        }

        // 4. Round standings slides
        var roundPlacesPart = FindRequiredSlide(
            slides: slides,
            name: settings.SlideRoundPlaces,
            issues: issues);

        var roundFirstPart = FindRequiredSlide(
            slides: slides,
            name: settings.SlideRoundFirst,
            issues: issues);

        if (roundRanks.Length > 0)
        {
            if (roundPlacesPart != null)
            {
                var placesEntries = roundRanks.Where(e => e.Rank > 1).ToArray();

                if (placesEntries.Length > 0)
                {
                    var avg = roundScores.Length > 0
                        ? roundScores.Average(x => x.Score)
                        : 0m;

                    FillPlacesSlide(
                        sp: roundPlacesPart,
                        slideName: settings.SlideRoundPlaces,
                        entries: placesEntries,
                        average: avg,
                        settings: settings,
                        issues: issues);

                    SetSlideVisibility(
                        sp: roundPlacesPart,
                        visible: true);
                }
                else
                {
                    SetSlideVisibility(
                        sp: roundPlacesPart,
                        visible: false);
                }
            }

            if (roundFirstPart != null)
            {
                // CalculateRanks orders regular winners before non-competitive ones
                FillWinnersSlide(sp: roundFirstPart,
                    slideName: settings.SlideRoundFirst,
                    entries: [.. roundRanks.Where(e => e.Rank == 1)],
                    settings: settings,
                    issues: issues);

                SetSlideVisibility(
                    sp: roundFirstPart,
                    visible: true);
            }
        }
        else
        {
            if (roundPlacesPart != null)
            {
                SetSlideVisibility(
                sp: roundPlacesPart,
                visible: false);
            }

            if (roundFirstPart != null)
            {
                SetSlideVisibility(
                sp: roundFirstPart,
                visible: false);
            }
        }

        // 5. Total standings and podium slides. Slides are only required where this export uses them.
        var showTotalPlacings = !isFirstRound || isFinalRound;

        var totalPlacesPart = showTotalPlacings
            ? FindRequiredSlide(
                slides: slides,
                name: settings.SlideAllPlacings,
                issues: issues)
            : FindSlide(
                slides: slides,
                name: settings.SlideAllPlacings);

        var goodByePart = isFinalRound
            ? FindRequiredSlide(
                slides: slides,
                name: settings.SlideGoodBye,
                issues: issues)
            : FindSlide(
                slides: slides,
                name: settings.SlideGoodBye);

        var podiumPart = isFinalRound
            ? FindRequiredSlide(
                slides: slides,
                name: settings.SlideAllPodium,
                issues: issues)
            : FindSlide(
                slides: slides,
                name: settings.SlideAllPodium);

        if (totalRanks.Length > 0)
        {
            if (totalPlacesPart != null)
            {
                var placingEntries = showTotalPlacings
                    ? totalRanks.Where(e => !isFinalRound || e.Rank >= 4).ToArray()
                    : [];

                if (placingEntries.Length > 0)
                {
                    var avg = totalScores.Length > 0
                        ? totalScores.Average(x => x.Score)
                        : 0m;

                    FillPlacesSlide(
                        sp: totalPlacesPart,
                        slideName: settings.SlideAllPlacings,
                        entries: placingEntries,
                        average: avg,
                        settings: settings,
                        issues: issues);

                    SetSlideVisibility(
                        sp: totalPlacesPart,
                        visible: true);
                }
                else
                {
                    SetSlideVisibility(
                        sp: totalPlacesPart,
                        visible: false);
                }
            }

            if (isFinalRound)
            {
                slides = AddPodiumSlides(
                    presoPart: presoPart,
                    slides: slides,
                    template: podiumPart,
                    ranks: totalRanks,
                    settings: settings,
                    issues: issues);

                if (goodByePart != null)
                {
                    SetSlideVisibility(
                    sp: goodByePart,
                    visible: true);
                }
            }
            else if (goodByePart != null)
            {
                SetSlideVisibility(
                sp: goodByePart,
                visible: false);
            }
        }
        else
        {
            if (totalPlacesPart != null)
            {
                SetSlideVisibility(
                sp: totalPlacesPart,
                visible: false);
            }

            if (goodByePart != null)
            {
                SetSlideVisibility(
                sp: goodByePart,
                visible: false);
            }
        }

        // The podium template only feeds the copies
        if (podiumPart != null)
        {
            SetSlideVisibility(
                sp: podiumPart,
                visible: false);
        }

        // 6. Tiebreaker slides, one copy of the template behind the placement slide of each tie
        var tiebreakersUsed = AddTiebreakerSlides(
            presoPart: presoPart,
            slides: slides,
            template: tiebreakerSlide,
            ties: FindTies(
                roundRanks: roundRanks,
                totalRanks: totalRanks,
                nonCompetitiveIds: GetNonCompetitiveIds(quizNight),
                isFinalRound: isFinalRound)
                .Where(t => ties?.Any(w => w.Scope == t.Scope && w.Rank == t.Rank) == true)
                .ToArray(),
            questions: tiebreakers ?? [],
            settings: settings,
            issues: issues);

        // !: checked in GetRoundSlides
        presoPart.Presentation!.Save();

        return issues.ToResult(format) with { TiebreakersUsed = tiebreakersUsed };
    }

    /// <summary>
    /// Ties of the given round that deserve a tiebreaker, in the order of their slides: the winners of the
    /// round, then place 3, 2 and 1 of the night if this is the final round. A tie needs two teams with the
    /// same score on the rank, at least one of them competing.
    /// </summary>
    public static Tie[] GetTies(Quiz quizNight, Guid roundId, PresentationType mode)
    {
        var rounds = quizNight.Rounds.OrderBy(r => r.CreatedAt).ToArray();

        var round = rounds.FirstOrDefault(r => r.Id == roundId)
            ?? throw new InvalidOperationException("Round not found.");

        var completedRounds = rounds
            .TakeWhile(r => r.Id != roundId)
            .Append(round)
            .ToArray();

        return FindTies(
            roundRanks: CalculateRanks(GetRoundScores(
                quizNight: quizNight,
                round: round)),
            totalRanks: CalculateRanks(GetTotalScores(
                quizNight: quizNight,
                completedRounds: completedRounds)),
            nonCompetitiveIds: GetNonCompetitiveIds(quizNight),
            isFinalRound: mode == PresentationType.Final);
    }

    #endregion Public Methods

    #region Private Methods

    /// <summary>
    /// Copies the podium template once for each of the places 3, 2 and 1 that has teams, in that order,
    /// each copy behind the one before (the first behind the template). Returns the slides including the copies.
    /// </summary>
    private static SlidePart[] AddPodiumSlides(PresentationPart presoPart, SlidePart[] slides, SlidePart? template,
        RankedTeam[] ranks, Settings settings, IssueService issues)
    {
        if (template == null)
        {
            return slides;
        }

        var result = new List<SlidePart>(slides);
        var placement = template;

        foreach (var rank in podiumRanks)
        {
            var entries = ranks.Where(e => e.Rank == rank).ToArray();

            if (entries.Length == 0)
            {
                continue;
            }

            var copy = CopySlide(
                presoPart: presoPart,
                template: template,
                placement: placement,
                name: GetPodiumSlideName(
                    rank: rank,
                    settings: settings));

            FillWinnersSlide(
                sp: copy,
                slideName: settings.SlideAllPodium,
                entries: entries,
                settings: settings,
                issues: issues);

            SetShapeText(
                sp: copy,
                slideName: settings.SlideAllPodium,
                shapeName: settings.ShapeTitle,
                text: GetPodiumTitle(
                    rank: rank,
                    settings: settings),
                issues: issues);

            SetSlideVisibility(
                sp: copy,
                visible: true);

            result.Add(copy);
            placement = copy;
        }

        return [.. result];
    }

    /// <summary>
    /// Adds a copy of the template behind the placement slide of every tie, filled with the next question.
    /// Returns the number of questions used. Ties without a question left or without a placement slide
    /// in the template are skipped and reported.
    /// </summary>
    private static int AddTiebreakerSlides(PresentationPart presoPart, SlidePart[] slides, SlidePart? template,
        Tie[] ties, Question[] questions, Settings settings, IssueService issues)
    {
        if (ties.Length == 0)
        {
            return 0;
        }

        if (template == null)
        {
            issues.AddMissingSlide(settings.SlideTiebreaker);
            return 0;
        }

        var used = 0;

        foreach (var tie in ties)
        {
            if (used >= questions.Length)
            {
                issues.AddWarning($"Not enough tiebreaker questions, no slide for {DescribeTie(tie)}.");
                continue;
            }

            var placementName = GetPlacementSlideName(
                tie: tie,
                settings: settings);

            var placement = FindSlide(
                slides: slides,
                name: placementName);

            if (placement == null)
            {
                issues.AddMissingSlide(placementName);
                continue;
            }

            var copy = CopySlide(
                presoPart: presoPart,
                template: template,
                placement: placement,
                name: $"{settings.SlideTiebreaker}{CopyNameSeparator}{used + 1}");

            SetShapeText(
                sp: copy,
                slideName: settings.SlideTiebreaker,
                shapeName: settings.ShapeTiebreakerQuestion,
                text: questions[used].Text,
                issues: issues);

            SetShapeText(
                sp: copy,
                slideName: settings.SlideTiebreaker,
                shapeName: settings.ShapeTiebreakerAnswer,
                text: questions[used].Answer,
                issues: issues);

            SetSlideVisibility(
                sp: copy,
                visible: true);

            used++;
        }

        // The template only feeds the copies
        SetSlideVisibility(
            sp: template,
            visible: false);

        return used;
    }

    private static RankedTeam[] CalculateRanks((Team Team, decimal Score, bool IsNonCompetitive)[] scores)
    {
        // Tie order within a rank, same comparer as dashboard and matrix
        var ordered = scores.OrderBy(x => x.Team.Name, TeamNameComparer.Instance).ToArray();
        return [.. ordered.Rank(x => x.Score, x => x.IsNonCompetitive)
            .Select(r => new RankedTeam(r.Item.Team, r.Item.Score, r.Rank))];
    }

    /// <summary>
    /// Run formatting of the paragraph's first run, or of its endParaRPr when the paragraph is empty.
    /// Both elements share the CT_TextCharacterProperties shape, so attributes and children carry over.
    /// Placeholders that were never typed into only ever carry endParaRPr.
    /// </summary>
    private static Drawing.RunProperties? CloneRunProperties(Drawing.Paragraph? paragraph)
    {
        if (paragraph?.Elements<Drawing.Run>().FirstOrDefault()?.RunProperties?.CloneNode(true)
            is Drawing.RunProperties fromRun)
        {
            return fromRun;
        }

        var endProperties = paragraph?.Elements<Drawing.EndParagraphRunProperties>().FirstOrDefault();
        if (endProperties == null)
        {
            return null;
        }

        var fromEnd = new Drawing.RunProperties();

        foreach (var attribute in endProperties.GetAttributes())
        {
            fromEnd.SetAttribute(attribute);
        }

        foreach (var child in endProperties.ChildElements)
        {
            fromEnd.AppendChild(child.CloneNode(true));
        }

        return fromEnd;
    }

    /// <summary>
    /// Copies the template slide right behind the placement slide, in the same section.
    /// Layout, images and other parts are shared with the template under the same relationship ids,
    /// the notes of the template stay with it.
    /// </summary>
    private static SlidePart CopySlide(PresentationPart presoPart, SlidePart template, SlidePart placement,
        string name)
    {
        var presentation = presoPart.Presentation
            ?? throw new InvalidOperationException("Presentation part is empty.");

        var slideIds = presentation.SlideIdList
            ?? throw new InvalidOperationException("The presentation has no slides.");

        // Unsaved changes of the template have to reach its part before the part is copied
        template.Slide?.Save();

        var copy = presoPart.AddNewPart<SlidePart>();

        using (var stream = template.GetStream())
        {
            copy.FeedData(stream);
        }

        foreach (var pair in template.Parts.Where(p => p.OpenXmlPart is not NotesSlidePart))
        {
            copy.AddPart(
                part: pair.OpenXmlPart,
                id: pair.RelationshipId);
        }

        var newId = slideIds
            .Elements<SlideId>()
            .Select(s => s.Id?.Value ?? 255u)
            .DefaultIfEmpty(255u)
            .Max() + 1u;

        var placementRelationshipId = presoPart.GetIdOfPart(placement);

        var placementId = slideIds
            .Elements<SlideId>()
            .First(s => s.RelationshipId?.Value == placementRelationshipId);

        placementId.InsertAfterSelf(new SlideId
        {
            Id = newId,
            RelationshipId = presoPart.GetIdOfPart(copy),
        });

        // Sections list their slides on their own, the copy joins the section of the placement slide
        presentation
            .Descendants<P14.SectionSlideIdListEntry>()
            .FirstOrDefault(e => e.Id?.Value == placementId.Id?.Value)
            ?.InsertAfterSelf(new P14.SectionSlideIdListEntry { Id = newId });

        if (copy.Slide?.CommonSlideData is { } data)
        {
            data.Name = name;
        }

        return copy;
    }

    /// <summary>
    /// Number of consecutively numbered shapes (Team1, Team2, ...) on the slide.
    /// The template decides how many winners fit, not the code.
    /// </summary>
    private static int CountNumberedShapes(SlidePart sp, string prefix)
    {
        var count = 0;

        while (HasShape(sp, $"{prefix}{count + 1}"))
        {
            count++;
        }

        return count;
    }

    private static string DescribeTie(Tie tie)
    {
        var place = tie.Scope == TieScope.Round
            ? "the round winners"
            : $"place {tie.Rank}";

        return $"{place} ({string.Join(", ", tie.TeamNames)})";
    }

    private static void FillPlacesSlide(SlidePart sp, string slideName, RankedTeam[] entries, decimal average,
        Settings settings, IssueService issues)
    {
        if (entries.Length == 0)
        {
            return;
        }

        var positions = string.Join("\n", entries.Select(e => $"{e.Rank}."));
        SetShapeText(
            sp: sp,
            slideName: slideName,
            shapeName: settings.ShapePositions,
            text: positions,
            issues: issues);

        var teams = string.Join("\n", entries.Select(e => e.Team.Name));
        SetShapeText(
            sp: sp,
            slideName: slideName,
            shapeName: settings.ShapeTeams,
            text: teams,
            issues: issues);

        var points = string.Join("\n", entries.Select(e => FormatScore(e.Score)));
        SetShapeText(
            sp: sp,
            slideName: slideName,
            shapeName: settings.ShapePoints,
            text: points,
            issues: issues);

        var avgText = FormatAverage(average);
        SetShapeText(
            sp: sp,
            slideName: slideName,
            shapeName: settings.ShapeAverage,
            text: avgText,
            issues: issues);
    }

    /// <summary>
    /// Fills the Team1..TeamN shapes and the Points shape of a winners or podium slide.
    /// Entries arrive in ranking order, regular teams first. The slide shows their score;
    /// a non-competitive team sharing the rank with a different score gets its own score behind the name.
    /// The entries are centered on the shapes (5 shapes: one team on 3, two on 2 and 3, three on 2 to 4),
    /// unused shapes are hidden.
    /// </summary>
    private static void FillWinnersSlide(SlidePart sp, string slideName, RankedTeam[] entries,
        Settings settings, IssueService issues)
    {
        var capacity = CountNumberedShapes(sp, settings.ShapeTeamPrefix);

        var slideScore = entries.Length > 0
            ? entries[0].Score
            : 0m;

        if (capacity == 0)
        {
            issues.AddMissingShape(
                slideName: slideName,
                shapeName: $"{settings.ShapeTeamPrefix}1");
        }
        else if (entries.Length > capacity)
        {
            var dropped = string.Join(", ", entries.Skip(capacity).Select(e => e.Team.Name));

            issues.AddWarning(
                $"{slideName}: {entries.Length} teams share this place, the slide has room for {capacity}. " +
                $"Not shown: {dropped}.");
        }

        var offset = GetCenterOffset(
            capacity: capacity,
            count: entries.Length);

        for (var index = 1; index <= capacity; index++)
        {
            var entryIndex = index - 1 - offset;
            var isUsed = entryIndex >= 0 && entryIndex < entries.Length;

            SetShapeText(
                sp: sp,
                slideName: slideName,
                shapeName: $"{settings.ShapeTeamPrefix}{index}",
                text: isUsed ? FormatWinnerName(entries[entryIndex], slideScore) : string.Empty,
                issues: issues);

            SetNamedShapeVisibility(
                sp: sp,
                name: $"{settings.ShapeTeamPrefix}{index}",
                visible: isUsed);
        }

        SetShapeText(
            sp: sp,
            slideName: slideName,
            shapeName: settings.ShapePoints,
            text: FormatScore(slideScore),
            issues: issues);
    }

    /// <summary>Like FindSlide, but records the slide as missing when the template lacks it.</summary>
    private static SlidePart? FindRequiredSlide(SlidePart[] slides, string name, IssueService issues)
    {
        var slidePart = FindSlide(
            slides: slides,
            name: name);

        if (slidePart == null)
        {
            issues.AddMissingSlide(name);
        }

        return slidePart;
    }

    private static SlidePart? FindSlide(SlidePart[] slides, string name)
    {
        var markerName = SlidePrefixMarker + name;

        return slides.FirstOrDefault(sp => sp.Slide?.CommonSlideData?.Name?.Value == name)
            ?? slides.FirstOrDefault(sp => sp.Slide?.Descendants<NonVisualDrawingProperties>()
                .Any(p => p.Name?.Value == markerName) == true);
    }

    /// <summary>The tie of the rank, null if fewer than two teams share its score or none of them competes.</summary>
    private static Tie? FindTie(TieScope scope, int rank, RankedTeam[] ranks, HashSet<Guid> nonCompetitiveIds)
    {
        var atRank = ranks.Where(r => r.Rank == rank).ToArray();

        // Regular teams share a rank only with the same score, non-competitive ones may differ
        var regular = atRank.FirstOrDefault(r => !nonCompetitiveIds.Contains(r.Team.Id));
        if (regular is null)
        {
            return null;
        }

        var tied = atRank
            .Where(r => r.Score == regular.Score)
            .ToArray();

        return tied.Length > 1
            ? new Tie(
                Scope: scope,
                Rank: rank,
                TeamNames: [.. tied.Select(r => r.Team.Name)])
            : null;
    }

    private static Tie[] FindTies(RankedTeam[] roundRanks, RankedTeam[] totalRanks, HashSet<Guid> nonCompetitiveIds,
        bool isFinalRound)
    {
        var result = new List<Tie?>
        {
            FindTie(
                scope: TieScope.Round,
                rank: 1,
                ranks: roundRanks,
                nonCompetitiveIds: nonCompetitiveIds),
        };

        if (isFinalRound)
        {
            // The podium is revealed from third to first place, the tiebreakers follow that order
            foreach (var rank in new[] { 3, 2, 1 })
            {
                result.Add(FindTie(
                    scope: TieScope.Total,
                    rank: rank,
                    ranks: totalRanks,
                    nonCompetitiveIds: nonCompetitiveIds));
            }
        }

        return [.. result.OfType<Tie>()];
    }

    private static string FormatAverage(decimal average)
    {
        var rounded = Math.Round(average, 1);
        var formatted = rounded.ToString("0.#", slideCulture);
        return $"{formatted} Punkte / Team";
    }

    private static string FormatQuestionCorrectText(int correct, int total)
    {
        if (total == 0)
        {
            return string.Empty;
        }

        if (correct == total)
        {
            return "Alle richtig";
        }

        if (correct == 0)
        {
            return "Keiner richtig";
        }

        return $"{correct}× richtig";
    }

    private static string FormatScore(decimal score)
    {
        var rounded = Math.Round(score, 1);
        if (rounded == 1m)
        {
            return "1 Punkt";
        }

        var formatted = rounded.ToString("0.#", slideCulture);
        return $"{formatted} Punkte";
    }

    private static string FormatWinnerName(RankedTeam entry, decimal slideScore)
    {
        return entry.Score == slideScore
            ? entry.Team.Name
            : $"{entry.Team.Name} ({FormatScore(entry.Score)})";
    }

    /// <summary>
    /// Number of shapes to skip so the entries sit in the middle. With an odd remainder the
    /// entries lean to the top: 5 shapes and 2 teams use shapes 2 and 3.
    /// </summary>
    private static int GetCenterOffset(int capacity, int count)
    {
        return count < capacity
            ? (capacity - count) / 2
            : 0;
    }

    private static HashSet<Guid> GetNonCompetitiveIds(Quiz quizNight)
    {
        return [.. quizNight.ParticipatingTeams
            .Where(p => p.IsNonCompetitive)
            .Select(p => p.TeamId)];
    }

    /// <summary>Name of the slide that shows the placement the tie is about.</summary>
    private static string GetPlacementSlideName(Tie tie, Settings settings)
    {
        if (tie.Scope == TieScope.Round)
        {
            return settings.SlideRoundFirst;
        }

        return GetPodiumSlideName(
            rank: tie.Rank,
            settings: settings);
    }

    /// <summary>Name of the copy of the podium template that shows the given place.</summary>
    private static string GetPodiumSlideName(int rank, Settings settings)
    {
        return $"{settings.SlideAllPodium}{CopyNameSeparator}{rank}";
    }

    private static string GetPodiumTitle(int rank, Settings settings)
    {
        return rank switch
        {
            3 => settings.TitlePodiumThird,
            2 => settings.TitlePodiumSecond,
            _ => settings.TitlePodiumFirst,
        };
    }

    /// <summary>
    /// Question slides in deck order, recognized by their Question shape.
    /// Standings and podium slides never carry one, so the two sets cannot overlap.
    /// </summary>
    private static SlidePart[] GetQuestionSlides(SlidePart[] slides, Settings settings)
    {
        return [.. slides.Where(sp => HasShape(
            sp: sp,
            name: settings.ShapeQuestion))];
    }

    private static TeamScore[] GetRoundScores(Quiz quizNight, Round round)
    {
        var roundTeamIds = round.GetTeamIds();
        var nonCompetitiveIds = GetNonCompetitiveIds(quizNight);

        return [.. quizNight.ParticipatingTeams
            .Select(pt => pt.Team)
            .Where(t => roundTeamIds.Contains(t.Id))
            .Select(t => (
                Team: t,
                Score: round.Answers.Where(a => a.TeamId == t.Id).Sum(a => a.Value.GetScore()),
                IsNonCompetitive: nonCompetitiveIds.Contains(t.Id)))];
    }

    private static SlidePart[] GetRoundSlides(PresentationPart presoPart, string name)
    {
        var presentation = presoPart.Presentation
            ?? throw new InvalidOperationException("Presentation part is empty.");

        var slideIds = presentation.SlideIdList?.Elements<SlideId>().ToArray() ?? [];
        var sections = presentation.Descendants<P14.Section>().ToArray();

        if (sections.Length > 0)
        {
            var section = sections.FirstOrDefault(s => string.Equals(
                    s.Name?.Value?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"No section named '{name}' found in the presentation.");

            var sectionIds = section.Descendants<P14.SectionSlideIdListEntry>()
                .Select(e => e.Id?.Value)
                .ToHashSet();

            slideIds = [.. slideIds.Where(s => sectionIds.Contains(s.Id?.Value))];
        }

        return [.. slideIds
            .Where(s => s.RelationshipId?.Value != null)
            // !: entries without a relationship id are filtered out above
            .Select(s => presoPart.GetPartById(s.RelationshipId!.Value!))
            .OfType<SlidePart>()];
    }

    private static TeamScore[] GetTotalScores(Quiz quizNight, Round[] completedRounds)
    {
        var nonCompetitiveIds = GetNonCompetitiveIds(quizNight);

        return [.. quizNight.ParticipatingTeams
            .Select(pt => pt.Team)
            .Select(t => (
                Team: t,
                Score: completedRounds
                    .SelectMany(r => r.Answers)
                    .Where(a => a.TeamId == t.Id)
                    .Sum(a => a.Value.GetScore()),
                IsNonCompetitive: nonCompetitiveIds.Contains(t.Id)))];
    }

    private static bool HasShape(SlidePart sp, string name)
    {
        return sp.Slide?.Descendants<Shape>()
            .Any(s => s.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value == name) == true;
    }

    private static PresentationFormat PrepareDocumentType(PresentationDocument doc)
    {
        switch (doc.DocumentType)
        {
            case PresentationDocumentType.Presentation:
                return new PresentationFormat(
                    Extension: ".pptx",
                    ContentType: ContentTypePresentation);

            case PresentationDocumentType.Slideshow:
                return new PresentationFormat(
                    Extension: ".ppsx",
                    ContentType: ContentTypeSlideshow);

            case PresentationDocumentType.Template:
                doc.ChangeDocumentType(PresentationDocumentType.Presentation);
                return new PresentationFormat(
                    Extension: ".pptx",
                    ContentType: ContentTypePresentation);

            default:
                throw new NotSupportedException($"Document type '{doc.DocumentType}' is not supported.");
        }
    }

    /// <summary>
    /// Removes the copies of a template slide (tiebreaker, podium) that an earlier export of this round
    /// left behind. A copy is named like the template, followed by a blank and its number.
    /// </summary>
    private static SlidePart[] RemoveCopies(PresentationPart presoPart, SlidePart[] slides,
        string templateName)
    {
        var prefix = $"{templateName}{CopyNameSeparator}";

        var copies = slides
            .Where(sp => sp.Slide?.CommonSlideData?.Name?.Value?.StartsWith(prefix, StringComparison.Ordinal) == true)
            .ToArray();

        if (copies.Length == 0)
        {
            return slides;
        }

        var presentation = presoPart.Presentation
            ?? throw new InvalidOperationException("Presentation part is empty.");

        foreach (var copy in copies)
        {
            var relationshipId = presoPart.GetIdOfPart(copy);

            var slideId = presentation.SlideIdList?
                .Elements<SlideId>()
                .FirstOrDefault(s => s.RelationshipId?.Value == relationshipId);

            if (slideId != null)
            {
                var entries = presentation
                    .Descendants<P14.SectionSlideIdListEntry>()
                    .Where(e => e.Id?.Value == slideId.Id?.Value)
                    .ToArray();

                foreach (var entry in entries)
                {
                    entry.Remove();
                }

                slideId.Remove();
            }

            presoPart.DeletePart(copy);
        }

        return [.. slides.Except(copies)];
    }

    /// <summary>
    /// Shows or hides the one shape with exactly this name. A prefix match would also catch
    /// Team10 when asking for Team1.
    /// </summary>
    private static void SetNamedShapeVisibility(SlidePart sp, string name, bool visible)
    {
        var properties = sp.Slide?.Descendants<Shape>()
            .Select(s => s.NonVisualShapeProperties?.NonVisualDrawingProperties)
            .FirstOrDefault(p => p?.Name?.Value == name);

        // Removing the attribute is the default state "visible", only hiding writes it
        properties?.Hidden = visible
            ? null
            : true;
    }

    private static void SetShapeText(SlidePart sp, string slideName, string shapeName, string text,
        IssueService issues)
    {
        var shape = sp.Slide?.Descendants<Shape>()
            .FirstOrDefault(s => s.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value == shapeName);

        if (shape?.TextBody == null)
        {
            issues.AddMissingShape(
                slideName: slideName,
                shapeName: shapeName);

            return;
        }

        var txBody = shape.TextBody;
        var firstPara = txBody.Elements<Drawing.Paragraph>().FirstOrDefault();
        var runProperties = CloneRunProperties(firstPara);

        txBody.RemoveAllChildren<Drawing.Paragraph>();

        foreach (var line in text.Split('\n'))
        {
            var para = new Drawing.Paragraph();
            if (firstPara?.ParagraphProperties?.CloneNode(true) is Drawing.ParagraphProperties pPr)
            {
                para.Append(pPr);
            }

            var run = new Drawing.Run();
            if (runProperties?.CloneNode(true) is Drawing.RunProperties rPr)
            {
                run.Append(rPr);
            }

            run.Append(new Drawing.Text(line));
            para.Append(run);
            txBody.Append(para);
        }

        if (!txBody.Elements<Drawing.Paragraph>().Any())
        {
            txBody.Append(new Drawing.Paragraph());
        }
    }

    /// <summary>Shows or hides all shapes whose name starts with the prefix.</summary>
    private static void SetShapeVisibility(SlidePart sp, string prefix, bool visible)
    {
        var shapes = sp.Slide?.Descendants<Shape>()
            .Where(s => s.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value?.StartsWith(prefix, StringComparison.Ordinal) == true)
            .ToArray() ?? [];

        foreach (var shape in shapes)
        {
            if (shape.NonVisualShapeProperties?.NonVisualDrawingProperties != null)
            {
                // Removing the attribute is the default state "visible", only hiding writes it
                shape.NonVisualShapeProperties.NonVisualDrawingProperties.Hidden = visible
                    ? null
                    : true;
            }
        }
    }

    private static void SetSlideVisibility(SlidePart sp, bool visible)
    {
        if (sp.Slide != null)
        {
            sp.Slide.Show = new BooleanValue(visible);
            sp.Slide.Save();
        }
    }

    #endregion Private Methods
}
