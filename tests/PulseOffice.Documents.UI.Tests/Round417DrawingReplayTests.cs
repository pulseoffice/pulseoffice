using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round417DrawingReplayTests
{
    private sealed class Canvas : IPageCanvas
    {
        public List<string> Drawn { get; } = [];

        public DocumentSize PageSize => new(Twip.FromPoints(400), Twip.FromPoints(400));

        public Twip MeasureText(string text, PrintFont font) => Twip.Zero;

        public void DrawImage(PageImage image, DocumentRect bounds) => Drawn.Add("image");

        public void FillRectangle(DocumentRect rect, PrintColor color) => Drawn.Add("path");

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) => Drawn.Add("path");

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, PulseOffice.Printing.TextAlignment alignment, PulseOffice.Printing.TextBaseline baseline) => Drawn.Add("text");

        public void DrawPath(PrintPath path) => Drawn.Add("path");
    }

    [Fact]
    public Task A_blurred_layer_becomes_a_picture_below_a_body_that_stays_vector() => FolioScene.Session.Dispatch(() =>
    {
        var blurred = new DrawingGroup { Effect = new ImmutableBlurEffect(4) };
        using (var context = blurred.Open()) context.FillRectangle(Brushes.Black, new Rect(5, 5, 20, 20));
        var body = new DrawingGroup();
        using (var context = body.Open()) context.FillRectangle(Brushes.Red, new Rect(0, 0, 20, 20));
        var canvas = new Canvas();

        new DrawingReplay().Split(new DrawingGroup { Children = [blurred, body] }).Paint(canvas, (_, ink) =>
        {
            Assert.True(ink.Right > 25);
            canvas.Drawn.Add("image");
        });

        Assert.Equal(["image", "path"], canvas.Drawn);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
