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

    [Fact]
    public Task A_pending_layout_shows_a_notice_after_the_head_until_it_completes() => FolioScene.Session.Dispatch(async () =>
    {
        var scene = new FolioScene();
        var editing = scene.Services.GetRequiredService<FolioEditingServices>();
        var notice = new FolioPendingLayoutNotice(scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>());
        var document = Long(3);
        var engine = editing.Engines();
        var layout = engine.Layout(document);
        using var gate = new ManualResetEventSlim();
        var pending = new FolioProgressiveLayout(_ => { gate.Wait(); return layout; });
        using var editor = new FolioEditor(new FolioPreparation(document, engine, layout, pending), new UndoStack(), editing, () => false);

        var shown = notice.Caption(editor);
        gate.Set();
        await pending.Completed;

        Assert.False(string.IsNullOrEmpty(shown));
        Assert.Contains(layout.Pages.Count.ToString(System.Globalization.CultureInfo.CurrentCulture), shown);
        Assert.Null(notice.Caption(editor));
    }, CancellationToken.None);
}
