using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round379DrawingReplayTests
{
    [Fact]
    public Task A_translucent_line_keeps_its_opacity_when_replayed() => FolioScene.Session.Dispatch(() =>
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
            context.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(51, 0, 0, 0)), 1), new Point(0, 10), new Point(100, 10));
        var canvas = new Canvas();

        new DrawingReplay().Split(group).Paint(canvas, (_, _) => { });

        Assert.Equal(0, canvas.Lines);
        var path = Assert.Single(canvas.Paths);
        Assert.InRange(path.StrokeOpacity, 0.19, 0.21);
        Assert.False(path.Bounds.IsEmpty);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Bold_text_of_a_recorded_drawing_is_replayed_bold() => FolioScene.Session.Dispatch(() =>
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
            context.DrawText(
                new FormattedText("Grafico", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), 14, Brushes.Black),
                new Point(0, 0));
        var canvas = new Canvas();

        new DrawingReplay().Split(group).Paint(canvas, (_, _) => { });

        Assert.NotEmpty(canvas.Runs);
        Assert.All(canvas.Runs, run => Assert.True(run.Font.Bold));
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Canvas : IPageCanvas
    {
        public int Lines { get; private set; }

        public List<PrintPath> Paths { get; } = [];

        public List<PrintGlyphRun> Runs { get; } = [];

        public DocumentSize PageSize => new(Twip.FromCentimeters(21), Twip.FromCentimeters(29.7));

        public Twip MeasureText(string text, PrintFont font) => Twip.Zero;

        public void DrawImage(PageImage image, DocumentRect bounds)
        {
        }

        public void FillRectangle(DocumentRect rect, PrintColor color)
        {
        }

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) => Lines++;

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, PulseOffice.Printing.TextAlignment alignment, PulseOffice.Printing.TextBaseline baseline)
        {
        }

        public void DrawPath(PrintPath path) => Paths.Add(path);

        public void DrawGlyphs(PrintGlyphRun run) => Runs.Add(run);
    }
}
