using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round395IndexEntryTests
{
    private readonly Fixture _f = new();

    private sealed class Pages : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => paragraphId[1..];

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => 9;
    }

    [Fact]
    public void Main_entries_are_bold_and_see_references_replace_the_page()
    {
        _f.Document.Body.Replace(
        [
            new ParagraphBlock("p0", string.Empty, DefaultStyleNames.TextBody),
            new ParagraphBlock("p1", "a", DefaultStyleNames.TextBody) { Marks = [new IndexEntryMark(0, "Mela", MarkEdge.Point)] },
            new ParagraphBlock("p2", "b", DefaultStyleNames.TextBody) { Marks = [new IndexEntryMark(0, "Mela", MarkEdge.Point) { MainEntry = true }] },
            new ParagraphBlock("p3", "c", DefaultStyleNames.TextBody) { Marks = [new IndexEntryMark(0, "Pomo", MarkEdge.Point) { SeeAlso = "Vedi Mela" }] },
        ]);

        _f.IndexEditing.Insert(_f.Document, _f.History, new DocumentPosition("p0", 0), new IndexDefinition(IndexKind.Alphabetical) { Hyperlinks = false }, new Pages());

        var lines = _f.Tree.Paragraphs(_f.IndexEditing.Indexes(_f.Document).Single().Content).ToList();
        Assert.Equal(["Mela, 1, 2", "Pomo, Vedi Mela"], lines.Select(paragraph => paragraph.Text));
        Assert.Equal([("1", false), ("2", true)], lines[0].Content.Runs.Where(run => run.Text is "1" or "2").Select(run => (run.Text, run.Bold)));
    }

    [Fact]
    public void Marking_all_occurrences_and_a_concordance_file_add_marks_outside_indexes()
    {
        _f.Document.Body.Replace(
        [
            new ParagraphBlock("p1", "Mela e mela, melanzana", DefaultStyleNames.TextBody),
            new ParagraphBlock("p2", "Pera", DefaultStyleNames.TextBody),
        ]);
        var marking = new IndexMarking(_f.Tree);
        var recorder = new EditRecorder(_f.Document, "index-entry");

        var entries = marking.Parse("# frutta\nmela;Mela;Frutta;;0;1\nPera\tFrutta:Pera\n");
        var marked = marking.Apply(_f.Document, recorder, entries);

        Assert.Equal(3, marked);
        var first = _f.Document.Body.Blocks.OfType<ParagraphBlock>().First().Marks.OfType<IndexEntryMark>().ToList();
        Assert.Equal([0, 7], first.Select(mark => mark.Offset));
        Assert.All(first, mark => Assert.Equal(["Frutta", "Mela"], mark.Path));
        Assert.Equal(["Frutta", "Pera"], _f.Document.Body.Blocks.OfType<ParagraphBlock>().Last().Marks.OfType<IndexEntryMark>().Single().Path);
        Assert.Equal(0, marking.Apply(_f.Document, recorder, entries));
    }
}
