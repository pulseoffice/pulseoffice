using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Formulas;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round351FolioExportTests
{
    [Fact]
    public Task A_formula_is_printed_as_text_and_lines_not_as_a_picture() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var canvas = new RecordingCanvas();

        var painted = scene.Services.GetRequiredService<IEmbeddedVectorPainter>()
            .Paint(canvas, new FormulaObject { Id = "f", Expression = "a over b" }, new LayoutRect(10, 10, 60, 40), new ObjectTransform(0), null);

        Assert.True(painted);
        Assert.Empty(canvas.Images);
        Assert.Contains("a", canvas.Glyphs);
        Assert.NotEmpty(canvas.Lines);
    }, CancellationToken.None);

    [Fact]
    public Task A_formula_is_sized_from_its_content_and_font_size() => FolioScene.Session.Dispatch(() =>
    {
        var sizes = new FolioScene().Services.GetRequiredService<IFormulaObjectRenderer>();

        var small = sizes.NaturalSize(new FormulaObject { Id = "f", Expression = "x + 1", FontSize = 11 });
        var large = sizes.NaturalSize(new FormulaObject { Id = "f", Expression = "x + 1", FontSize = 22 });
        var wide = sizes.NaturalSize(new FormulaObject { Id = "f", Expression = "x + y + z + w + v + u + t + s", FontSize = 11 });

        Assert.InRange(small.Height.ToPoints(), 11, 24);
        Assert.True(large.Height.Value > small.Height.Value * 1.6);
        Assert.True(wide.Width.Value > small.Width.Value * 2);
    }, CancellationToken.None);

    [Fact]
    public void An_index_title_can_be_taken_in_another_language_than_the_interface()
    {
        var texts = new TextCatalog(UiLanguage.Italian);

        Assert.Equal("Sommario", texts["folio.index.kind.contents"]);
        Assert.Equal("Table of contents", texts.In(UiLanguage.English, "folio.index.kind.contents"));
    }

    private sealed class RecordingCanvas : IPageCanvas
    {
        public List<PageImage> Images { get; } = [];

        public List<string> Glyphs { get; } = [];

        public List<DocumentPoint> Lines { get; } = [];

        public DocumentSize PageSize => new(Twip.FromCentimeters(21), Twip.FromCentimeters(29.7));

        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * font.SizePoints / 2);

        public void DrawImage(PageImage image, DocumentRect bounds) => Images.Add(image);

        public void FillRectangle(DocumentRect rect, PrintColor color)
        {
        }

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) => Lines.Add(from);

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, PulseOffice.Printing.TextAlignment alignment, PulseOffice.Printing.TextBaseline baseline) => Glyphs.Add(text);

        public void DrawPath(PrintPath path)
        {
        }
    }
}
