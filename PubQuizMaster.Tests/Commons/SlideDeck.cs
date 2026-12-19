using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using Drawing = DocumentFormat.OpenXml.Drawing;
using P14 = DocumentFormat.OpenXml.Office2010.PowerPoint;

namespace PubQuizMaster.Tests.Commons;

/// <summary>
/// Builds minimal presentations in memory and reads their slides back.
/// Only the parts ExportService touches exist, the files are not meant to be opened in PowerPoint.
/// </summary>
public static class SlideDeck
{
    #region Private Fields

    private const string OriginalText = "Template";

    #endregion Private Fields

    #region Public Methods

    public static MemoryStream Create(SlideSpec[] slides,
        PresentationDocumentType type = PresentationDocumentType.Presentation)
    {
        var result = new MemoryStream();

        using (var document = PresentationDocument.Create(result, type))
        {
            var presentationPart = document.AddPresentationPart();
            var slideIds = new SlideIdList();
            var sections = new Dictionary<string, List<uint>>();
            var id = 256U;

            foreach (var spec in slides)
            {
                var slidePart = presentationPart.AddNewPart<SlidePart>();
                slidePart.Slide = CreateSlide(spec);

                slideIds.Append(new SlideId
                {
                    Id = id,
                    RelationshipId = presentationPart.GetIdOfPart(slidePart),
                });

                if (spec.Section is not null)
                {
                    if (!sections.TryGetValue(spec.Section, out var ids))
                    {
                        sections[spec.Section] = ids = [];
                    }

                    ids.Add(id);
                }

                id++;
            }

            presentationPart.Presentation = new Presentation(slideIds);

            if (sections.Count > 0)
            {
                AppendSections(
                    presentation: presentationPart.Presentation,
                    sections: sections);
            }
        }

        result.Position = 0;

        return result;
    }

    public static PresentationDocumentType GetDocumentType(MemoryStream deck)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);

        return document.DocumentType;
    }

    /// <summary>Font size of the first run of a shape.</summary>
    public static int? GetFontSize(MemoryStream deck, string slide, string shape)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);

        return GetShape(document, slide, shape)
            .Descendants<Drawing.Run>()
            .First()
            .RunProperties?.FontSize?.Value;
    }

    /// <summary>Names of the slides in deck order.</summary>
    public static string[] GetSlideNames(MemoryStream deck)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);
        var presentationPart = document.PresentationPart!;

        return [.. presentationPart.Presentation!.SlideIdList!
            .Elements<SlideId>()
            .Select(s => ((SlidePart)presentationPart.GetPartById(s.RelationshipId!.Value!)).Slide!.CommonSlideData!.Name!.Value!)];
    }

    /// <summary>Text of a shape, paragraphs separated by line feeds.</summary>
    public static string GetText(MemoryStream deck, string slide, string shape)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);
        var paragraphs = GetShape(document, slide, shape).TextBody!
            .Elements<Drawing.Paragraph>()
            .Select(p => p.InnerText);

        return string.Join("\n", paragraphs);
    }

    public static bool IsShapeVisible(MemoryStream deck, string slide, string shape)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);
        var properties = GetShape(document, slide, shape).NonVisualShapeProperties!.NonVisualDrawingProperties!;

        return properties.Hidden?.Value != true;
    }

    public static bool IsSlideVisible(MemoryStream deck, string slide)
    {
        deck.Position = 0;
        using var document = PresentationDocument.Open(deck, isEditable: false);

        return GetSlide(document, slide).Show?.Value != false;
    }

    #endregion Public Methods

    #region Private Methods

    private static void AppendSections(Presentation presentation, Dictionary<string, List<uint>> sections)
    {
        var list = new P14.SectionList();

        foreach (var (name, ids) in sections)
        {
            var entries = new P14.SectionSlideIdList(ids.Select(i => new P14.SectionSlideIdListEntry { Id = i }));

            list.Append(new P14.Section(entries)
            {
                Name = name,
                Id = $"{{{Guid.NewGuid()}}}",
            });
        }

        presentation.Append(new PresentationExtensionList(
            new PresentationExtension(list) { Uri = "{521415D9-36F7-43E2-AB2F-B90AF26B5E84}" }));
    }

    private static Shape CreateShape(string name, uint id)
    {
        return new Shape(
            new NonVisualShapeProperties(
                new NonVisualDrawingProperties { Id = id, Name = name },
                new NonVisualShapeDrawingProperties(),
                new ApplicationNonVisualDrawingProperties()),
            new ShapeProperties(),
            new TextBody(
                new Drawing.BodyProperties(),
                new Drawing.Paragraph(
                    new Drawing.Run(
                        new Drawing.RunProperties { FontSize = 4200 },
                        new Drawing.Text(OriginalText)))));
    }

    private static Slide CreateSlide(SlideSpec spec)
    {
        var tree = new ShapeTree(
            new NonVisualGroupShapeProperties(
                new NonVisualDrawingProperties { Id = 1U, Name = string.Empty },
                new NonVisualGroupShapeDrawingProperties(),
                new ApplicationNonVisualDrawingProperties()),
            new GroupShapeProperties());

        var id = 2U;

        foreach (var shape in spec.Shapes)
        {
            tree.Append(CreateShape(shape, id++));
        }

        return new Slide(new CommonSlideData(tree) { Name = spec.Name });
    }

    private static Shape GetShape(PresentationDocument document, string slide, string shape)
    {
        return GetSlide(document, slide)
            .Descendants<Shape>()
            .Single(s => s.NonVisualShapeProperties?.NonVisualDrawingProperties?.Name?.Value == shape);
    }

    private static Slide GetSlide(PresentationDocument document, string name)
    {
        return document.PresentationPart!.SlideParts
            .Select(p => p.Slide!)
            .Single(s => s.CommonSlideData?.Name?.Value == name);
    }

    #endregion Private Methods
}
