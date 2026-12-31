using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Marks;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class NotePageNumberTests
{
    private static LayoutFixture Document()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Document.Notes.FootnoteSettings = f.Document.Notes.FootnoteSettings with { Restart = NoteNumbering.Page };
        foreach (var id in new[] { "a", "cell", "b", "c" }) f.Document.Notes.Add(new Note(id, NoteKind.Footnote, new BlockContainer([new ParagraphBlock("n" + id, "note")])));
        f.Add("one").Marks = [new NoteMark(1, "a")];
        f.Document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([new ParagraphBlock("in", "cell") { Marks = [new NoteMark(1, "cell")] }]))])], [Twip.FromPoints(100)]));
        f.Add("two").Marks = [new NoteMark(1, "b")];
        f.Add("three", paragraph => paragraph with { PageBreakBefore = true }).Marks = [new NoteMark(1, "c")];
        return f;
    }

    [Fact]
    public void Written_citations_count_the_notes_of_each_page_tables_included()
    {
        var f = Document();

        var citations = f.Services.GetRequiredService<INoteCitations>().Of(f.Document);

        Assert.Equal(["1", "2", "3", "1"], new[] { "a", "cell", "b", "c" }.Select(id => citations[id]));
    }

    [Fact]
    public void A_web_view_does_not_change_the_written_citations()
    {
        var f = Document();
        f.Services.GetRequiredService<IContinuousLayout>().Page = new ContinuousPage(null);
        f.Layout();

        Assert.Equal("1", f.Services.GetRequiredService<INoteCitations>().Of(f.Document)["c"]);
    }

    [Fact]
    public void The_layout_on_screen_is_reused_until_the_document_changes()
    {
        var f = Document();
        var record = f.Services.GetRequiredService<INotePageRecord>();
        Assert.Null(record.Known(f.Document));
        f.Layout();
        Assert.Equal(0, record.Known(f.Document)!["c"]);
        f.Document.Raise();
        Assert.Null(record.Known(f.Document));
    }
}
