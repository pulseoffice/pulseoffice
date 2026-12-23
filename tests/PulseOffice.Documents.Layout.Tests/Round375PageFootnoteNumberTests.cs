using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Marks;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round375PageFootnoteNumberTests
{
    [Fact]
    public void An_endnote_on_the_page_takes_no_slot_of_the_footnotes_restarting_per_page()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Document.Notes.FootnoteSettings = f.Document.Notes.FootnoteSettings with { Restart = NoteNumbering.Page };
        f.Document.Notes.Add(new Note("a", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("npa", "nota")])));
        f.Document.Notes.Add(new Note("e", NoteKind.Endnote, new BlockContainer([new ParagraphBlock("npe", "fine")])));
        f.Document.Notes.Add(new Note("b", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("npb", "nota")])));
        var block = f.Add("riga");
        block.Marks = [new NoteMark(1, "a"), new NoteMark(2, "e"), new NoteMark(3, "b")];

        var citations = f.Layout().Pages[0].Lines.Where(line => line.ParagraphId == block.Id)
            .SelectMany(line => line.Line.Runs.Where(run => run.Kind == GlyphRunKind.Citation).Select(run => run.Text.Trim())).ToList();

        Assert.Equal(3, citations.Count);
        Assert.Equal("1", citations[0]);
        Assert.Equal("2", citations[2]);
    }
}
