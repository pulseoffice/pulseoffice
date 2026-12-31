using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Drawing.Assets;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LinkedRangePasteTests(SharedExchangeSuite shared) : IClassFixture<SharedExchangeSuite>
{
    [Fact]
    public Task A_range_pasted_as_a_linked_picture_follows_its_source_in_folio() => shared.Dispatch(async () =>
    {
        var suite = await Copied(ModuleKind.Documents);

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.LinkedPicture));
        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.LinkedTable));

        var folio = suite.Folio;
        var ranges = suite.Service<IFolioRangeLinks>();
        Assert.Equal([RangeLinkForm.Table, RangeLinkForm.Picture], ranges.Links(folio.Document).Select(range => range.Form));
        Assert.Contains("before", Svg(((EmbeddedContent)folio.Document.Objects.All.Single().Content).Value), StringComparison.Ordinal);
        var reader = suite.Service<ISheetRangeLinkReader>();
        Assert.All(await reader.ReadAsync(ranges.Links(folio.Document), CancellationToken.None), reading => Assert.False(reading.IsNew));

        ranges.Relink(folio, ranges.Links(folio.Document).ToDictionary(range => range.Id, range => (SheetRangeLink?)(range.Link with { Refresh = RangeLinkRefresh.Every(5) })));
        Assert.All(ranges.Links(folio.Document), range => Assert.Equal(5, range.Link.Refresh.Minutes));
        suite.Sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("after") };
        var steps = folio.History.StatePoint;
        folio = suite.Folio;
        await suite.Run("folio.tools.updateLinks");
        Assert.Contains("after", Svg(((EmbeddedContent)folio.Document.Objects.All.Single().Content).Value), StringComparison.Ordinal);
        Assert.Contains("after", folio.Document.Body.Blocks.OfType<TableBlock>().Single().Rows[0].Cells[0].Content.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text));
        suite.Undo(ModuleKind.Documents);
        Assert.Same(steps, folio.History.StatePoint);
        Assert.Contains("before", Svg(((EmbeddedContent)folio.Document.Objects.All.Single().Content).Value), StringComparison.Ordinal);
    }, CancellationToken.None);

    [Fact]
    public Task A_range_pasted_as_a_linked_picture_follows_its_source_in_deck() => shared.Dispatch(async () =>
    {
        var suite = await Copied(ModuleKind.Presentations);
        Assert.True(await suite.Paste(ModuleKind.Presentations, ExchangePasteMode.LinkedPicture));
        suite.Sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("after") };

        var deck = suite.Deck;
        await suite.Run("deck.tools.updateLinks");

        var picture = deck.CurrentSlide()!.Elements.OfType<ObjectElement>().Single(element => element.Content.RangeLink is not null);
        Assert.Contains("after", Svg(picture.Content), StringComparison.Ordinal);
    }, CancellationToken.None);

    private async Task<ExchangeSuite> Copied(ModuleKind target)
    {
        var suite = await shared.Renewed(ModuleKind.Sheets, target);
        var book = Path.Combine(PulseOffice.Testing.TestTemp.Root, Guid.NewGuid().ToString("N") + ".ods");
        suite.Ledger.SelectRange(new CellRange(new CellAddress(0, 0), new CellAddress(1, 1)));
        suite.Service<IDocumentWorkspace>().Active!.RestoreLocation(book);
        suite.Sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("before") };
        suite.Sheet[new CellAddress(1, 1)] = new Cell { Value = CellValue.Number(5) };
        Assert.True(await suite.Copy(ModuleKind.Sheets));
        return suite;
    }

    private static string Svg(EmbeddedObject content) => Assert.IsType<VectorGraphicObject>(content).Asset.SvgContent!;
}
