using Avalonia.Threading;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Exchange;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round410CrossModulePasteTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    [Fact]
    public Task A_ledger_range_pasted_into_folio_keeps_the_sheet_font() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("Nome") };
        suite.Sheet[new CellAddress(1, 0)] = new Cell { Value = CellValue.Text("Alfa") };
        suite.Ledger.SelectRange(new CellRange(new CellAddress(0, 0), new CellAddress(1, 0)));
        Assert.True(await suite.Copy(ModuleKind.Sheets));

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.Table));

        var table = Assert.Single(suite.Folio.Document.Body.Blocks.OfType<TableBlock>());
        var paragraph = table.Rows[1].Cells[0].Content.Blocks.OfType<ParagraphBlock>().First().Content;
        Assert.Contains(paragraph.EffectiveRuns(), run => run.Font == "Calibri");
    }, CancellationToken.None);

    [Fact]
    public Task Folio_text_with_a_table_pasted_into_deck_keeps_both_the_text_and_the_table() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var editor = suite.Folio;
        editor.Type("Prima riga");
        editor.Insert((writer, at) => writer.InsertTable(editor.Document, editor.History, at, 1, 2), "insert-table");
        editor.SelectAll();
        Assert.True(await suite.Copy(ModuleKind.Documents));

        suite.Deck.Select([]);
        Assert.Equal(ExchangePasteMode.FormattedText, (await suite.Exchange.ModesAsync(ModuleKind.Presentations))[0]);
        Assert.True(await suite.Paste(ModuleKind.Presentations));

        var slide = suite.Deck.CurrentSlide()!;
        Assert.Contains(slide.Elements.OfType<TextElement>(), element => element.Text.PlainText.Contains("Prima riga", StringComparison.Ordinal));
        Assert.Contains(slide.Elements.OfType<ObjectElement>(), element => element.Content is PulseOffice.Document.Embedding.DataTableObject);
    }, CancellationToken.None);

    [Fact]
    public Task Underlined_folio_text_pasted_into_a_ledger_cell_keeps_the_underline() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var editor = suite.Folio;
        editor.Type("Prima riga");
        editor.SelectAll();
        editor.Toggle(PulseOffice.Documents.UI.Editing.CharacterToggle.Underline);
        Assert.True(await suite.Copy(ModuleKind.Documents));

        suite.Ledger.SelectRange(new CellRange(new CellAddress(3, 3), new CellAddress(3, 3)));
        Assert.Equal(ExchangePasteMode.FormattedText, (await suite.Exchange.ModesAsync(ModuleKind.Sheets))[0]);
        Assert.True(await suite.Paste(ModuleKind.Sheets));

        var cell = suite.Sheet[new CellAddress(3, 3)];
        Assert.Equal("Prima riga", cell.Value.ToString());
        Assert.True(suite.Ledger.Workbook!.Styles.Get(cell.StyleId).Font.Underline);
    }, CancellationToken.None);

    [Fact]
    public Task A_wide_deck_text_frame_pasted_into_folio_fits_the_text_column() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var target = suite.Deck;
        var slide = target.CurrentSlide()!;
        var frame = new TextElement
        {
            Id = "wide",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(25), Twip.FromCentimeters(5)),
            Text = new RichText(PlaceholderRole.Free, [new TextParagraph("Titolo rosso")]),
        };
        target.Actions.InsertElement(slide, frame);
        target.Select([frame]);
        Dispatcher.UIThread.RunJobs();
        Assert.True(await suite.Copy(ModuleKind.Presentations));

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.Objects));

        var placed = Assert.Single(suite.Folio.Document.Objects.All);
        var column = suite.Service<PulseOffice.Documents.Editing.IPageTextWidth>().At(suite.Folio.Document, suite.Folio.Caret.ParagraphId);
        Assert.True(placed.Size.Width.Value <= column);
        Assert.Equal(5.0 / 25.0, placed.Size.Height.Value / (double)placed.Size.Width.Value, 2);
    }, CancellationToken.None);

    [Fact]
    public void A_deck_title_becomes_a_portable_frame_with_the_theme_font_its_runs_and_its_anchor()
    {
        var title = new TextElement
        {
            Id = "t",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(10), Twip.FromCentimeters(3)),
            Text = new RichText(PlaceholderRole.Title, [new TextParagraph("Rosso nero") { MajorFont = true, Runs = [new TextRun("Rosso ") { Bold = true }, new TextRun("nero")] }])
            {
                Frame = TextFrame.Default with { Anchor = TextAnchor.Middle },
            },
        };
        var theme = new Theme { Name = "t", Fonts = new FontScheme { Major = "Inter Display", Minor = "Inter" } };

        var shape = new DeckPortableTextBox(new ShapeRichText()).Portable(title, theme)!;

        Assert.Equal(TextVerticalPlacement.Middle, shape.Style.Text.Vertical);
        var runs = new ShapeRichText().ToRich(shape).Paragraphs.Single().Runs;
        Assert.All(runs, run => Assert.Equal("Inter Display", run.Font));
        Assert.True(runs.First(run => run.Text.StartsWith("Rosso", StringComparison.Ordinal)).Bold);
        Assert.False(runs.First(run => run.Text.StartsWith("nero", StringComparison.Ordinal)).Bold);
    }
}
