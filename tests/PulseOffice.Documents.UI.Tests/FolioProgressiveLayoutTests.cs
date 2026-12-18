using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioProgressiveLayoutTests
{
    private static TextDocument Long(int paragraphs)
    {
        var document = new TextDocument();
        document.Body.Replace([.. Enumerable.Range(0, paragraphs).Select(index => new ParagraphBlock("p" + index, "Paragraph " + index))]);
        return document;
    }

    [Fact]
    public void Only_long_documents_get_a_head_of_the_first_blocks()
    {
        var plan = new FolioProgressivePlan();

        Assert.Null(plan.Head(Long(10)));
        var head = plan.Head(Long(FolioProgressivePlan.Threshold));
        Assert.Equal(FolioProgressivePlan.HeadBlocks, head!.Body.Count);
    }

    [Fact]
    public Task The_editor_shows_the_head_read_only_and_adopts_the_whole_layout() => FolioScene.Session.Dispatch(async () =>
    {
        var scene = new FolioScene();
        var editing = scene.Services.GetRequiredService<FolioEditingServices>();
        var document = Long(FolioProgressivePlan.Threshold);
        var head = new FolioProgressivePlan().Head(document)!;
        var engine = editing.Engines();
        var whole = document.Clone();
        var background = editing.Engines();
        var pending = new FolioProgressiveLayout(observer => background.Layout(whole, observer));
        using var editor = new FolioEditor(new FolioPreparation(document, engine, engine.Layout(head), pending), new UndoStack(), editing, () => false);
        var shown = editor.Layout.Pages.Count;

        var full = await pending.Completed;
        editor.Adopt(full);

        Assert.Same(pending, editor.Progressive);
        Assert.False(pending.IsPending);
        Assert.True(full.Pages.Count > shown);
        Assert.Equal(full.Pages.Count, pending.PagesSoFar);
        Assert.Equal(full.Pages.Count, editor.Layout.Pages.Count);
    }, CancellationToken.None);
}
