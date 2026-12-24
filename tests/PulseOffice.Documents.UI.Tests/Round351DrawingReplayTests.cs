using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round351DrawingReplayTests
{
    [Fact]
    public Task Lines_and_plain_rectangles_of_a_recorded_drawing_are_replayed_as_vectors() => FolioScene.Session.Dispatch(() =>
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
        {
            context.DrawLine(new Pen(Brushes.Black, 1), new Point(0, 0), new Point(10, 4));
            context.FillRectangle(Brushes.Red, new Rect(0, 0, 10, 5));
        }
        var canvas = new Canvas();

        var parts = new DrawingReplay().Split(group);
        parts.Paint(canvas, (_, _) => { });

        Assert.False(parts.HasPictures);
        Assert.Equal(1, canvas.Lines);
        Assert.Equal(new PrintColor(255, 0, 0), Assert.Single(canvas.Paths).Fill);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Canvas : IPageCanvas
    {
        public int Lines { get; private set; }

        public List<PrintPath> Paths { get; } = [];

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
    }
}
