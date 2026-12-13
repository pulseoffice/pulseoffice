using Avalonia.Media.Imaging;
using PulseOffice.Drawing.Assets;
using PulseOffice.Documents.Blocks;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CellRangePasteSpecialTests(HeadlessDesktopSession headless)
{
    private static readonly CellRange Range = new(new CellAddress(0, 0), new CellAddress(1, 1));

    [Fact]
    public Task A_copied_range_pastes_as_formatted_text_and_as_the_picture_taken_at_copy_time() => headless.Session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var ledger = suite.Ledger;
        var sheet = suite.Sheet;
        var styled = ledger.Workbook!.Styles.Intern(CellStyle.Default with
        {
            BackgroundHex = "#FFFF00",
            Font = CellFont.Default with { Bold = true, ColorHex = "#DC2626" },
        });
        sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("Month"), StyleId = styled, ExplicitStyle = true };
        sheet[new CellAddress(0, 1)] = new Cell { Value = CellValue.Text("Sales") };
        sheet[new CellAddress(1, 0)] = new Cell { Value = CellValue.Text("Jan") };
        sheet[new CellAddress(1, 1)] = new Cell { Value = CellValue.Number(12) };
        ledger.SelectRange(Range);
        Assert.True(await suite.Copy(ModuleKind.Sheets));
        var picture = suite.Exchange.Last!.Find(ExchangeFlavor.Png)!;
        sheet.Clear();

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.FormattedText));
        var folio = suite.Folio;
        var paragraphs = folio.Document.Body.Blocks.OfType<ParagraphBlock>().ToList();
        Assert.Equal(["Month\tSales", "Jan\t12"], paragraphs.Select(paragraph => paragraph.Text).Where(text => text.Length > 0));
        Assert.Empty(folio.Document.Body.Blocks.OfType<TableBlock>());
        var first = paragraphs[0].Content.EffectiveRuns()[0];
        Assert.True(first is { Text: "Month", Bold: true, Color: 0xFFDC2626 });
        Assert.DoesNotContain(paragraphs[0].Content.EffectiveRuns().Skip(1), run => run.Bold);
        Assert.True(picture.IsDeferred);
        suite.Undo(ModuleKind.Documents);
        Assert.DoesNotContain(folio.Document.Body.Blocks.OfType<ParagraphBlock>(), paragraph => paragraph.Text.Length > 0);

        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.Image));
        var placed = Assert.Single(folio.Document.Objects.All);
        Assert.Equal(placed.Id, folio.SelectedObjectId);
        Assert.Equal(picture.Size, placed.Size);
        using var decoded = new Bitmap(new MemoryStream(picture.Data.ToArray()));
        var pixels = new BitmapPixels().Read(decoded);
        var corner = (pixels.Width * 8 + 8) * 4;
        Assert.Equal(new byte[] { 0, 255, 255, 255 }, pixels.Pixels[corner..(corner + 4)]);
        suite.Undo(ModuleKind.Documents);
        Assert.Empty(folio.Document.Objects.All);

        Assert.True(await suite.Paste(ModuleKind.Presentations, ExchangePasteMode.Image));
        Assert.IsType<RasterImageObject>(Assert.IsType<ObjectElement>(Assert.Single(suite.Deck.SelectedMany())).Content);
    }, CancellationToken.None);

    [Fact]
    public Task A_range_too_large_for_a_picture_is_refused_in_the_status_bar() => headless.Session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var ledger = suite.Ledger;
        suite.Sheet[new CellAddress(0, 0)] = new Cell { Value = CellValue.Text("top") };
        suite.Sheet[new CellAddress(1500, 0)] = new Cell { Value = CellValue.Text("bottom") };
        ledger.SelectRange(new CellRange(new CellAddress(0, 0), new CellAddress(1500, 0)));
        Assert.True(await suite.Copy(ModuleKind.Sheets));

        Assert.False(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.Image));

        Assert.Empty(suite.Folio.Document.Objects.All);
        Assert.Contains(suite.Service<INotificationHistory>().Entries,
            entry => entry.Notification.Message == suite.Service<ITextCatalog>()["status.exchange.pictureTooLarge"]);
    }, CancellationToken.None);
}
