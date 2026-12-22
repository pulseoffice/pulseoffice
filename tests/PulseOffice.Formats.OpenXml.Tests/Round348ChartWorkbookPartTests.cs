using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round348ChartWorkbookPartTests
{
    [Fact]
    public void The_embedded_chart_workbook_is_an_xlsx_part()
    {
        var themes = new ThemeCatalog();
        var master = new MasterFactory().CreateStandard(themes.Default);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "c1",
            Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(4000), new Twip(3000)),
            Content = new ChartDefinition
            {
                Id = "chart1", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty,
                InlineData = new ChartData(["Nord", "Sud"], [new ChartSeries("Vendite", [120, 90])]),
            },
        });
        deck.AddExisting(slide);

        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using var package = PresentationDocument.Open(buffer, false);
        var embedded = package.PresentationPart!.SlideParts.Single().ChartParts.Single().Parts.Select(pair => pair.OpenXmlPart).OfType<EmbeddedPackagePart>().Single();
        Assert.EndsWith(".xlsx", embedded.Uri.OriginalString, StringComparison.Ordinal);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", embedded.ContentType);
    }
}
