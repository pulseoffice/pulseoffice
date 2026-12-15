using System.Text;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioTablePlainTextTests
{
    [Fact]
    public Task Table_text_is_tab_separated_and_html_is_a_table() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(_ => { });
        var document = scene.Document;
        TableCell Cell(string text) => new(new BlockContainer([new ParagraphBlock(document.NextId("p"), text)]));
        var table = new TableBlock(document.NextId("t"),
            [new TableRow([Cell("A1"), Cell("B1")]), new TableRow([Cell("A2"), Cell("B2")])],
            [Twip.FromCentimeters(3), Twip.FromCentimeters(3)]);
        var fragment = new DocumentFragment(new BlockContainer([table]), document.Styles, [], [], []);

        var representations = scene.Services.GetRequiredService<IFolioRichTransfer>().Export(fragment, "A1\nB1\nA2\nB2");

        Assert.Equal("A1\tB1\nA2\tB2", Encoding.UTF8.GetString(representations.Single(item => item.Flavor == ExchangeFlavor.Text).Data.ToArray()));
        Assert.Contains("<table", Encoding.UTF8.GetString(representations.Single(item => item.Flavor == ExchangeFlavor.Html).Data.ToArray()), StringComparison.OrdinalIgnoreCase);
    }, CancellationToken.None);
}
