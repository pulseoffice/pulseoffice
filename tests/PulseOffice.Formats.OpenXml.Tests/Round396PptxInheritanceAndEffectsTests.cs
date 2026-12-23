using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round396PptxInheritanceAndEffectsTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();

    private (Presentation Deck, Slide Slide) TitledDeck(Func<TextElement, TextElement>? change = null)
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleAndContent);
        var seed = master.Template(SlideLayout.TitleAndContent).PlaceholderFor(PlaceholderRole.Title, 0)!.Seed;
        var title = slide.Elements.OfType<TextElement>().First(element => element.Text.Role == PlaceholderRole.Title);
        var titled = title with { Text = title.Text with { Paragraphs = [seed with { Text = "Hello" }] } };
        slide.Replace(change is null ? titled : change(titled));
        deck.AddExisting(slide);
        return (deck, slide);
    }

    private P.Shape TitleShape(PresentationDocument document) =>
        document.PresentationPart!.SlideParts.Single().Slide!.Descendants<P.Shape>()
            .First(shape => shape.Descendants<P.PlaceholderShape>().Any(ph => ph.Type?.Value == P.PlaceholderValues.Title));

    [Fact]
    public void A_title_at_its_layout_place_follows_the_layout_and_carries_only_its_own_formatting()
    {
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(TitledDeck().Deck, buffer).Succeeded);
        buffer.Position = 0;
        var moved = new DocumentRect(Twip.FromCentimeters(3), Twip.FromCentimeters(9), Twip.FromCentimeters(20), Twip.FromCentimeters(3));
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var shape = TitleShape(document);
            Assert.Null(shape.ShapeProperties!.Transform2D);
            var run = shape.Descendants<D.Run>().Single().RunProperties!;
            Assert.Null(run.FontSize);
            Assert.Null(run.Bold);
            Assert.Null(run.GetFirstChild<D.LatinFont>());

            var layoutTitle = document.PresentationPart!.SlideParts.Single().SlideLayoutPart!.SlideLayout!.Descendants<P.Shape>()
                .First(each => each.Descendants<P.PlaceholderShape>().Any(ph => ph.Type?.Value == P.PlaceholderValues.Title));
            var transform = layoutTitle.ShapeProperties!.Transform2D!;
            transform.Offset = new D.Offset { X = Emu.FromTwips(moved.Left).Value, Y = Emu.FromTwips(moved.Top).Value };
            transform.Extents = new D.Extents { Cx = Emu.FromTwips(moved.Width).Value, Cy = Emu.FromTwips(moved.Height).Value };
        }

        buffer.Position = 0;
        var back = new PptxReader(_themes, _masters).Read(buffer).Value!;
        var title = back.Slides.Single().Elements.OfType<TextElement>().First(element => element.Text.Role == PlaceholderRole.Title);
        Assert.InRange(title.Bounds.Top.Value, moved.Top.Value - 2, moved.Top.Value + 2);
        Assert.InRange(title.Bounds.Left.Value, moved.Left.Value - 2, moved.Left.Value + 2);
        var seed = back.Master.Template(SlideLayout.TitleAndContent).PlaceholderFor(PlaceholderRole.Title, 0)!.Seed;
        Assert.Equal(seed.FontSize, title.Text.Paragraphs.Single().EffectiveRuns().Single().FontSize);
    }

    [Fact]
    public void A_moved_title_keeps_its_own_place_and_a_changed_run_keeps_its_own_size()
    {
        var place = new DocumentRect(Twip.FromCentimeters(2), Twip.FromCentimeters(12), Twip.FromCentimeters(18), Twip.FromCentimeters(2));
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(TitledDeck(title => title with
        {
            Bounds = place,
            Text = title.Text with { Paragraphs = [title.Text.Paragraphs[0] with { FontSize = 50 }] },
        }).Deck, buffer).Succeeded);
        buffer.Position = 0;
        using var document = PresentationDocument.Open(buffer, false);
        var shape = TitleShape(document);
        Assert.NotNull(shape.ShapeProperties!.Transform2D);
        Assert.Equal(5000, shape.Descendants<D.Run>().Single().RunProperties!.FontSize!.Value);
    }

    [Fact]
    public void Theme_effect_styles_are_written_read_and_resolve_a_shape_effect_reference()
    {
        var shadow = ShapeShadow.Default with { Enabled = true, ColorHex = "#000000", Opacity = 0.7, Blur = new Twip(80), OffsetX = new Twip(0), OffsetY = new Twip(150) };
        var theme = _themes.Default with { Effects = new EffectScheme { Intense = new ThemeEffect { Shadow = shadow } } };
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master, Size = SlideSize.Widescreen };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement { Id = "box", Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(3000), new Twip(2000)), Content = new ShapeObject { Id = "box", Shape = ShapeKind.Rectangle } });
        deck.AddExisting(slide);

        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using (var document = PresentationDocument.Open(buffer, true))
        {
            var effects = document.PresentationPart!.SlideMasterParts.First().ThemePart!.Theme!.ThemeElements!.FormatScheme!.EffectStyleList!.Elements<D.EffectStyle>().ToList();
            Assert.NotNull(effects[2].Descendants<D.OuterShadow>().SingleOrDefault());
            var box = document.PresentationPart.SlideParts.Single().Slide!.Descendants<P.Shape>().Single(shape => shape.Descendants<D.PresetGeometry>().Any(geometry => geometry.Preset?.Value == D.ShapeTypeValues.Rectangle) && !shape.Descendants<P.PlaceholderShape>().Any());
            box.ShapeProperties!.GetFirstChild<D.EffectList>()?.Remove();
            box.ShapeStyle?.Remove();
            box.InsertAfter(new P.ShapeStyle(
                new D.LineReference(new D.SchemeColor { Val = D.SchemeColorValues.Accent1 }) { Index = 2 },
                new D.FillReference(new D.SchemeColor { Val = D.SchemeColorValues.Accent1 }) { Index = 1 },
                new D.EffectReference(new D.SchemeColor { Val = D.SchemeColorValues.Accent1 }) { Index = 3 },
                new D.FontReference(new D.SchemeColor { Val = D.SchemeColorValues.Light1 }) { Index = D.FontCollectionIndexValues.Minor }), box.ShapeProperties);
        }

        buffer.Position = 0;
        var back = new PptxReader(_themes, _masters).Read(buffer).Value!;
        Assert.True(back.Theme.Effects.Intense.Shadow.Enabled);
        Assert.Equal(0.7, back.Theme.Effects.Intense.Shadow.Opacity, 2);
        var read = back.Slides.Single().Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<ShapeObject>().Single();
        Assert.True(read.Style.Shadow.Enabled);
    }
}
