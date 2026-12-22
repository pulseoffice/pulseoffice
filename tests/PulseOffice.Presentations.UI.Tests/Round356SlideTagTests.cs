using PulseOffice.Charts;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round356SlideTagTests
{
    private readonly SlideStructureTags _tags = new();

    private static ObjectElement Placed(string id, PulseOffice.Document.Embedding.EmbeddedObject content) =>
        new() { Id = id, Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(1000), new Twip(1000)), Content = content };

    [Fact]
    public void A_plain_shape_is_no_figure_and_a_chart_is_described_by_its_series()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        var shape = Placed("shape", new PulseOffice.Drawing.Shapes.ShapeObject { Id = "shape", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle });
        var chart = Placed("chart", new ChartDefinition
        {
            Id = "chart", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty,
            InlineData = new ChartData(["A"], [new ChartSeries("Vendite", [1])]),
        });
        slide.Add(shape);
        slide.Add(chart);

        Assert.Null(_tags.For(slide, shape));
        var tag = _tags.For(slide, chart)!;
        Assert.Equal(PrintRole.Figure, tag.Role);
        Assert.Equal("Vendite", tag.Alternate);
    }
}
