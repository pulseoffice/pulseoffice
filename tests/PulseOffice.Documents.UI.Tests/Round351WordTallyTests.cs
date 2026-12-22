using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Controls;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round351WordTallyTests
{
    [Fact]
    public void After_an_edit_only_the_changed_paragraph_is_counted_again()
    {
        var document = new TextDocument();
        var paragraphs = Enumerable.Range(0, 200).Select(index => new ParagraphBlock("p" + index, "one two three")).ToList();
        foreach (var paragraph in paragraphs) document.Body.Add(paragraph);
        var counter = new CountingStatistics();
        var tally = new FolioWordTally(new PlainText(), counter);

        Assert.Equal(600, tally.Words(document, paragraphs));
        var first = counter.Calls;
        paragraphs[150].Content = paragraphs[150].Content.WithRuns([new PulseOffice.Text.Rich.TextRun("one two three four")]);
        document.Raise();

        Assert.Equal(601, tally.Words(document, paragraphs));
        Assert.Equal(200, first);
        Assert.Equal(1, counter.Calls - first);
    }

    private sealed class PlainText : ICountedText
    {
        public IEnumerable<string> Of(TextDocument document, IEnumerable<ParagraphBlock> paragraphs) => paragraphs.Select(paragraph => paragraph.Text);
    }

    private sealed class CountingStatistics : IDocumentStatisticsCounter
    {
        private readonly DocumentStatisticsCounter _inner = new();

        public int Calls { get; private set; }

        public DocumentStatistics Count(IEnumerable<string> paragraphs)
        {
            Calls++;
            return _inner.Count(paragraphs);
        }
    }
}
