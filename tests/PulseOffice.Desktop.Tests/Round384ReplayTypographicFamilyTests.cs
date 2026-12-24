using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Printing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round384ReplayTypographicFamilyTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Semibold_text_of_a_bundled_family_is_replayed_under_its_typographic_family() => headless.Session.Dispatch(() =>
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
            context.DrawText(
                new FormattedText("Hello", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("fonts:Inter#Inter"), FontStyle.Normal, FontWeight.SemiBold), 14, Brushes.Black),
                new Point(0, 0));
        var canvas = new Canvas();

        new DrawingReplay().Split(group).Paint(canvas, (_, _) => { });

        Assert.NotEmpty(canvas.Runs);
        Assert.All(canvas.Runs, run => Assert.Equal(("Inter", true), (run.Font.Family, run.Font.Bold)));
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
