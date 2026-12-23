using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Printing;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Controls.Text.Editing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round376DeckTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private static RichTextFieldServices Services()
    {
        var composer = new PulseOffice.UI.Controls.Text.Rich.TextFrameComposer(new ListLabels());
        return new RichTextFieldServices(composer, new PulseOffice.UI.Controls.Text.Rich.RichTextFramePainter(composer),
            new PulseOffice.UI.Controls.Text.Rich.TextCaretGeometry(), new PlainTextPositions(),
            new InlineEditingServices(new CaretRowNavigation(), new PulseOffice.Text.Input.PreeditComposer(), null), new CaretWord(), new TextEditSplice(),
            new PulseOffice.UI.Controls.Text.TextEditingFocus());
    }

    private static RichTextField Field(string text)
    {
        var field = new RichTextField(Services(), 1);
        field.Load(new RichText(PlaceholderRole.Body, [new TextParagraph(text) { FontSize = 12 }]), new Theme { Name = "t" });
        field.Box.SelectionStart = text.Length;
        field.Box.SelectionEnd = text.Length;
        return field;
    }

    private static RichText Bold(RichText text, (int Start, int End)? range) => new RichTextFormatter().SetChar(text, range, CharAttribute.Bold, true);

    private sealed class Companion : ContentControl, PulseOffice.UI.Controls.Text.ITextEditingCompanion;

    [Fact]
    public Task A_format_at_a_collapsed_caret_in_the_notes_applies_to_the_text_typed_next() => Session.Dispatch(() =>
    {
        var field = Field("Plain ");

        field.Format(Bold);
        Assert.True(field.PendingProbe()!.Text.Paragraphs[0].EffectiveRuns().Single(run => run.Text.Contains('x', StringComparison.Ordinal)).Bold);
        field.Box.Text = "Plain bold";

        var runs = field.Text.Paragraphs[0].EffectiveRuns();
        Assert.Contains(runs, run => run.Text == "bold" && run.Bold);
        Assert.Contains(runs, run => run.Text == "Plain " && !run.Bold);
        Assert.Null(field.PendingProbe());
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_notes_stay_the_format_target_while_a_command_surface_has_the_focus() => Session.Dispatch(() =>
    {
        var field = Field("one");
        var ribbonButton = new Button { Content = "B" };
        var elsewhere = new TextBox();
        var window = new Window { Content = new StackPanel { Children = { field, new Companion { Content = ribbonButton }, elsewhere } } };
        window.Show();
        try
        {
            field.Box.Focus();
            Dispatcher.UIThread.RunJobs();
            ribbonButton.Focus();
            Dispatcher.UIThread.RunJobs();
            Assert.True(field.IsActive);

            elsewhere.Focus();
            Dispatcher.UIThread.RunJobs();
            Assert.False(field.IsActive);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_video_with_a_poster_draws_the_poster() => Session.Dispatch(() =>
    {
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==");
        var media = new MediaElement
        {
            Id = "v",
            Kind = MediaKind.Video,
            Data = [1],
            MimeType = "video/mp4",
            PosterData = png,
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, new Twip(1440), new Twip(1080)),
        };
        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(8, 6), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
            new MediaElementPainter(new DrawingObjectRenderer(), new PulseOffice.Drawing.Assets.ImageHeader())
                .Paint(new SlideScene(context, new Rect(0, 0, 8, 6), 0.05, new Theme { Name = "t" }, new SlidePalette(Colors.Transparent, Colors.Transparent), default), media);

        var pixel = new byte[4];
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(4);
        try
        {
            bitmap.CopyPixels(new PixelRect(1, 1, 1, 1), buffer, 4, 4);
            System.Runtime.InteropServices.Marshal.Copy(buffer, pixel, 0, 4);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }
        Assert.True(pixel[2] > 200 && pixel[1] < 60 && pixel[0] < 60, string.Join(",", pixel));
    }, TestContext.Current.CancellationToken);

    private sealed class Glyphs : IPageCanvas
    {
        public List<PrintGlyphRun> Runs { get; } = [];

        public DocumentSize PageSize { get; } = new(Twip.FromPoints(600), Twip.FromPoints(800));

        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * font.SizePoints * 0.5);

        public void FillRectangle(DocumentRect rect, PrintColor color) { }

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, PulseOffice.Printing.TextAlignment alignment = PulseOffice.Printing.TextAlignment.Left, PulseOffice.Printing.TextBaseline baseline = PulseOffice.Printing.TextBaseline.Middle) { }

        public void DrawPath(PrintPath path) { }

        public void DrawImage(PageImage image, DocumentRect bounds) { }

        public void DrawGlyphs(PrintGlyphRun run) => Runs.Add(run);
    }

    [Fact]
    public Task Printed_notes_keep_their_character_formats() => Session.Dispatch(() =>
    {
        var deck = new Presentation();
        var slide = new Slide("s", SlideLayout.Blank)
        {
            NotesText = new RichText(PlaceholderRole.Body, [new TextParagraph("Plain slanted") { FontSize = 12, Runs = [new TextRun("Plain "), new TextRun("slanted") { Italic = true }] }]),
        };
        deck.AddExisting(slide);
        var notes = new SlidePagePainter(new SlideRenderer(new DrawingObjectRenderer(), new FakeTextCatalog())).NotesFor(deck, slide);
        var canvas = new Glyphs();

        notes.Paint(canvas, new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromPoints(400), Twip.FromPoints(200)), 12);

        Assert.False(notes.IsEmpty);
        Assert.Contains(canvas.Runs, run => run.Font.Italic && run.Text.Contains("slanted", StringComparison.Ordinal));
        Assert.Contains(canvas.Runs, run => !run.Font.Italic && run.Text.Contains("Plain", StringComparison.Ordinal));
    }, TestContext.Current.CancellationToken);
}
