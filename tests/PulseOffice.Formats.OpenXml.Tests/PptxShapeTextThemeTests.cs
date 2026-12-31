using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxShapeTextThemeTests
{
    [Fact]
    public void Text_of_a_shape_and_shapes_of_the_master_follow_the_theme_after_a_save()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var colours = new ThemeColours();
        var theme = themes.Default;
        var (first, second) = (colours.Linked(theme, ColorRole.Accent2), colours.Linked(theme, ColorRole.Accent3));
        ObjectElement Shape(string id) => new()
        {
            Id = id,
            Bounds = new(Twip.FromCentimeters(2), Twip.FromCentimeters(2), Twip.FromCentimeters(6), Twip.FromCentimeters(4)),
            Content = new ShapeObject
            {
                Id = id, Shape = ShapeKind.Rectangle, Text = "one two",
                Style = ShapeStyle.Default with
                {
                    Fill = ShapeFill.Default with { ColorHex = second.ResolvedHex, Theme = second },
                    Text = ShapeTextStyle.Default with { ColorHex = first.ResolvedHex, Theme = first },
                },
                Runs = id == "slide" ? [new ShapeTextRun("one "), new ShapeTextRun("two") { ColorHex = second.ResolvedHex, Theme = second }] : null,
            },
        };
        var master = masters.CreateStandard(theme) with { Objects = [Shape("master")] };
        var deck = new Presentation { Theme = theme, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(Shape("slide"));
        deck.AddExisting(slide);
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        var back = new PptxReader(themes, masters).Read(buffer).Value!;
        var other = theme with { Colors = theme.Colors with { Accent2 = 0xFF112233, Accent3 = 0xFF445566 } };
        var follower = new ThemeColourFollower();

        var text = (ShapeObject)((ObjectElement)follower.Recoloured(Assert.Single(back.Slides[0].Elements), other)).Content;
        Assert.Contains("#445566", text.Runs!.Select(run => run.ColorHex));
        Assert.True(text.Style.Text.ColorHex == "#112233" || text.Runs![0].ColorHex == "#112233");

        var decoration = (ShapeObject)((ObjectElement)Assert.Single(follower.Recoloured(back.Master, other).Objects)).Content;
        Assert.Equal(("#445566", "#112233"), (decoration.Style.Fill.ColorHex, decoration.Style.Text.ColorHex));
    }
}
