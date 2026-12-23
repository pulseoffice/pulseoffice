using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Revisions;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round387MergeFormattingTests
{
    private readonly ServiceProvider _services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
    private readonly RevisionSignature _bruno = new("Bruno", DateTimeOffset.UnixEpoch);

    private TextDocument Document(ParagraphBlock paragraph)
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Body.Replace([paragraph]);
        return document;
    }

    [Fact]
    public void Merging_brings_the_other_documents_bold_and_alignment_as_tracked_format_changes()
    {
        var current = Document(new ParagraphBlock("a1", "Alpha beta"));
        var other = Document(new ParagraphBlock("b1", new TextParagraph(string.Empty) { Align = TextAlign.Center }
            .WithRuns([new TextRun("Alpha "), new TextRun("beta") { Bold = true }])));
        var history = new UndoStack();

        var count = _services.GetRequiredService<IDocumentComparison>().Merge(current, other, history, _bruno);

        Assert.Equal(2, count);
        var paragraph = Assert.IsType<ParagraphBlock>(current.Body[0]);
        Assert.Equal(TextAlign.Center, paragraph.Content.Align);
        Assert.False(Assert.Single(current.Changes.All.OfType<FormatChange>()).PreviousRuns.Single().Bold);
        Assert.Single(current.Changes.All.OfType<ParagraphFormatChange>());

        history.Undo();
        Assert.Equal(TextAlign.Left, Assert.IsType<ParagraphBlock>(current.Body[0]).Content.Align);
    }
}
