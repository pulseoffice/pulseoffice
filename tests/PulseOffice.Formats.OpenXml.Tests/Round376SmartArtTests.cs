using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round376SmartArtTests
{
    private const string Link = "http://www.web.de/";

    private Presentation Read(string name)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Fixtures", "PowerPoint", name));
        var result = new PptxReader(new ThemeCatalog(), new MasterFactory()).Read(stream);
        Assert.True(result.Succeeded);
        return result.Value!;
    }

    private IEnumerable<string?> Links(IEnumerable<SlideElement> elements) =>
        elements.SelectMany(element => element switch
        {
            TextElement text => text.Text.Paragraphs.SelectMany(paragraph => paragraph.EffectiveRuns()).Select(run => run.Hyperlink),
            ObjectElement { Content: ShapeObject shape } => shape.Runs?.Select(run => run.Link) ?? [],
            _ => [],
        });

    [Fact]
    public void An_empty_fallback_drawing_falls_back_to_the_generated_layout()
    {
        var slide = Read("smartart-org-chart.pptx").Slides[0];

        var diagram = Assert.Single(slide.Diagrams);
        Assert.NotEmpty(diagram.Members);
        Assert.NotEmpty(slide.Elements);
    }

    [Fact]
    public void A_hyperlink_in_the_drawing_part_is_resolved_against_the_drawing_relationships()
    {
        var slide = Read("smartart-hprocess9-four-nodes.pptx").Slides[0];

        Assert.Contains(Link, Links(slide.Elements));
    }

    [Fact]
    public void Saved_diagram_parts_keep_their_relationships_and_validate()
    {
        var deck = Read("smartart-hprocess9-four-nodes.pptx");
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        using var document = PresentationDocument.Open(buffer, false);
        var slide = document.PresentationPart!.SlideParts.First();
        Assert.Contains(slide.DiagramDataParts.Single().HyperlinkRelationships, relationship => relationship.Uri.OriginalString == Link);
        Assert.Contains(slide.DiagramPersistLayoutParts.Single().HyperlinkRelationships, relationship => relationship.Uri.OriginalString == Link);
        Assert.DoesNotContain(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Microsoft365).Validate(document, TestContext.Current.CancellationToken),
            error => error.Description.Contains("relationship", StringComparison.OrdinalIgnoreCase));
    }
}
