using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class TableRangeLinkTests
{
    private static readonly SheetRangeLink Link = new("/data/book.ods", "Sheet1", "A1:A1");

    private readonly ITableRangeLinks _links;
    private readonly TextDocument _document;
    private readonly UndoStack _history = new();

    public TableRangeLinkTests()
    {
        var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        _links = services.GetRequiredService<ITableRangeLinks>();
        _document = services.GetRequiredService<ITextDocumentFactory>().Create();
        _document.Body.Replace([new ParagraphBlock("p0", "before"), Table("t1", "old", Link)]);
    }

    private static TableBlock Table(string id, string text, SheetRangeLink? link) =>
        new(id, [new TableRow([new TableCell(new BlockContainer([new ParagraphBlock(id + "p", text)]))])], [Twip.FromPoints(100)]) { RangeLink = link, Name = "Linked" };

    private static string Text(TableBlock table) => ((ParagraphBlock)table.Cell(0, 0).Content.Blocks[0]).Text;

    [Fact]
    public void Refresh_replaces_the_content_keeps_the_link_and_undoes_in_one_step()
    {
        var fresh = new DocumentFragment(new BlockContainer([Table("x", "new", null)]), _document.Styles, [], [], []);

        _links.Refresh(_document, _history, "t1", fresh);

        var table = Assert.Single(_links.Linked(_document));
        Assert.Equal("new", Text(table));
        Assert.Equal(Link, table.RangeLink);
        Assert.Equal("Linked", table.Name);
        _history.Undo();
        Assert.Equal("old", Text(Assert.Single(_links.Linked(_document))));
    }

    [Fact]
    public void Breaking_the_link_keeps_the_content_and_changing_the_source_keeps_sheet_and_range()
    {
        _links.Relink(_document, _history, "t1", Link with { Source = "/other/book.xlsx" });
        Assert.Equal("/other/book.xlsx", Assert.Single(_links.Linked(_document)).RangeLink!.Source);

        _links.Relink(_document, _history, "t1", null);

        Assert.Empty(_links.Linked(_document));
        Assert.Equal("old", Text(_document.Body.Blocks.OfType<TableBlock>().Single()));
        _history.Undo();
        Assert.Single(_links.Linked(_document));
    }
}
