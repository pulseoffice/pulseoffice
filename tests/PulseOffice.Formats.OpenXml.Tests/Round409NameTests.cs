using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;
using F = PulseOffice.Formats.OpenXml.Tests.Round409ShapeLookFixture;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round409NameTests(F fixture) : IClassFixture<F>
{
    private static ObjectElement Placed(string id, string? name, ShapeFill fill) => new()
    {
        Id = id,
        Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(3), Twip.FromCentimeters(2)),
        Content = new ShapeObject { Id = id, Shape = ShapeKind.Rectangle, Name = name, Text = "Label", Style = ShapeStyle.Default with { Fill = fill } },
    };

    [Fact]
    public void Shapes_are_written_under_their_real_names_and_still_read_back_as_shapes()
    {
        var deck = fixture.Empty();
        deck.Slides[0].Add(Placed("one", "Logo", ShapeFill.Default));
        deck.Slides[0].Add(Placed("two", null, ShapeFill.Default));

        var read = fixture.ThroughPptx(deck, out var xml);
        Assert.Contains("name=\"Logo\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"DeckShape\"", xml, StringComparison.Ordinal);
        var shapes = read.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<ShapeObject>().ToList();
        Assert.Equal(2, shapes.Count);
        Assert.Contains(shapes, shape => shape.Name == "Logo");
        Assert.Contains(shapes, shape => shape.Name is null);
    }

    [Fact]
    public void Odp_fill_definitions_have_neutral_names_and_are_shared()
    {
        var hatch = ShapeFill.Default with { Kind = ShapeFillKind.Hatch };
        var deck = fixture.Empty();
        deck.Slides[0].Add(Placed("one", null, hatch));
        deck.Slides[0].Add(Placed("two", null, hatch));

        fixture.ThroughOdp(deck, out var xml);
        Assert.DoesNotContain("tratteggio", xml, StringComparison.Ordinal);
        Assert.Contains("draw:display-name=\"Hatch 1\"", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("Hatch 2", xml, StringComparison.Ordinal);
    }
}
