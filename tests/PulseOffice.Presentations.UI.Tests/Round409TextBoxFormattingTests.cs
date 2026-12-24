using PulseOffice.Document.Commands;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations.UI.ObjectFormatting;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round409TextBoxFormattingTests
{
    private sealed class SquareBooleans : IShapeBooleans
    {
        public IReadOnlyList<MergedPiece> Merge(ShapeMerge operation, IReadOnlyList<MergeOperand> operands) =>
            [new MergedPiece(new ShapeGeometry().Outline(ShapeKind.Rectangle), 0, 0, 200, 100)];
    }

    private static readonly PulseOffice.UI.Commands.CommandContext Ctx = new(PulseOffice.Foundation.Modules.ModuleKind.Presentations, default, PulseOffice.UI.Commands.DocumentState.DocumentOpen);

    private static readonly DocumentRect Area = new(Twip.Zero, Twip.Zero, Twip.FromCentimeters(4), Twip.FromCentimeters(2));

    private static (ActiveDeckContext Context, Slide Slide, UndoStack History, Presentation Deck) Scene(IReadOnlyList<SlideElement> elements, Func<IReadOnlyList<SlideElement>, IReadOnlyList<SlideElement>> selected)
    {
        var history = new UndoStack();
        var slide = new Slide("s1", SlideLayout.Blank);
        var deck = new Presentation();
        deck.AddExisting(slide);
        foreach (var element in elements) slide.Add(element);
        var context = new ActiveDeckContext();
        context.Attach(new DeckTarget(deck, new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog()), () => slide, () => 0, () => { },
            _ => { }, () => false, () => selected([.. slide.Elements]).FirstOrDefault(), () => selected([.. slide.Elements]), _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));
        return (context, slide, history, deck);
    }

    private static TextElement Box(string id) => new()
    {
        Id = id,
        Bounds = Area,
        Text = new RichText(PlaceholderRole.Free, []).WithPlainText("Caption"),
    };

    [Fact]
    public void A_plain_text_box_gets_a_fill_a_shadow_and_alt_text_from_the_format_panel()
    {
        var (context, slide, history, _) = Scene([Box("t")], all => all);
        var target = new DeckFormatSource(context, new FormatEditRounds(), new FakeTextCatalog()).Current!;
        Assert.IsType<DeckTextFormatTarget>(target);
        Assert.IsType<ShapeObject>(target.Content);

        target.ChangeContent("effects.shadow", content => content is ShapeObject shape
            ? shape with { Style = shape.Style with { Fill = ShapeFill.Default, Shadow = shape.Style.Shadow with { Enabled = true } } } : content);
        ((ILabelledFormatTarget)target).ChangeLabels("altText", new ObjectLabels(null, "Title", "Described"));

        var text = (TextElement)slide.Find("t")!;
        Assert.True(text.Backdrop!.Style.Shadow.Enabled);
        Assert.True(text.Backdrop.Fill.IsVisible);
        Assert.Equal("Described", text.Description);
        history.Undo();
        history.Undo();
        Assert.Null(((TextElement)slide.Find("t")!).Backdrop);
    }

    [Fact]
    public void Removing_every_paint_drops_the_backdrop()
    {
        var (context, slide, _, _) = Scene([Box("t") with { Backdrop = new TextBackdrop(ShapeKind.Rectangle, ShapeFill.Default, ShapeLine.None) }], all => all);
        new DeckFormatSource(context, new FormatEditRounds(), new FakeTextCatalog()).Current!
            .ChangeContent("fill", content => content is ShapeObject shape ? shape with { Style = shape.Style with { Fill = ShapeFill.None } } : content);
        Assert.Null(((TextElement)slide.Find("t")!).Backdrop);
    }

    [Fact]
    public async Task Merge_union_replaces_the_selected_shapes_with_one_freeform_in_one_step()
    {
        ObjectElement Shape(string id) => new() { Id = id, Bounds = Area, Content = new ShapeObject { Id = id, Shape = ShapeKind.Ellipse } };
        var (context, slide, history, _) = Scene([Shape("a"), Shape("b")], all => all);
        var commands = new DeckMergeCommands(context, new ShapeMerging(new SquareBooleans(), new ShapeGeometry())).GetCommands().ToList();
        var union = commands.Single(command => command.Id.Value == "deck.object.merge.union");
        Assert.True(union.EnabledWhen!(Ctx));

        await union.Execute(Ctx, CancellationToken.None);
        var merged = Assert.Single(slide.Elements.OfType<ObjectElement>());
        Assert.IsType<FreeformObject>(merged.Content);
        history.Undo();
        Assert.Equal(2, slide.Elements.Count);
    }
}
