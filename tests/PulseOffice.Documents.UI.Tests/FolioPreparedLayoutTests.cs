using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Editing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioPreparedLayoutTests
{
    private static TextDocument Filled(IServiceProvider services, int paragraphs)
    {
        var document = services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Body.Replace([.. Enumerable.Range(0, paragraphs).Select(index => (Block)new ParagraphBlock("p" + index, "Paragraph number " + index + " with some words to wrap"))]);
        return document;
    }

    [Fact]
    public Task A_layout_prepared_off_the_interface_thread_is_the_editor_layout_and_edits_relayout_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var editing = scene.Services.GetRequiredService<FolioEditingServices>();
        var reference = Filled(scene.Services, 120);
        using var plain = new FolioEditor(reference, new PulseOffice.Document.Commands.UndoStack(), editing, () => false);
        var document = Filled(scene.Services, 120);

        var engine = editing.Engines();
        var prepared = new FolioPreparation(document, engine, engine.Layout(document, new PaginationObserver(null, CancellationToken.None)));
        using var editor = new FolioEditor(prepared, new PulseOffice.Document.Commands.UndoStack(), editing, () => false);

        Assert.Same(prepared.Layout, editor.Layout);
        Assert.Equal(plain.Layout.Pages.Count, editor.Layout.Pages.Count);
        editor.PlaceCaret(new DocumentPosition("p0", 0), false);
        editor.Type("New words at the start ");
        Assert.NotSame(prepared.Layout, editor.Layout);
        Assert.StartsWith("New words", ((ParagraphBlock)document.Body.Blocks[0]).Text, StringComparison.Ordinal);
    }, CancellationToken.None);
}
