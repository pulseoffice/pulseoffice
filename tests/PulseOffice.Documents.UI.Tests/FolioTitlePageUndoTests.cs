using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using TextParagraph = PulseOffice.Text.Rich.TextParagraph;
using TextRun = PulseOffice.Text.Rich.TextRun;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioTitlePageUndoTests
{
    private static ParagraphBlock Paragraph(TextDocument document, string text, bool pageBreak = false) =>
        new(document.NextId("p"), new TextParagraph(text) { Runs = [new TextRun(text)], PageBreakBefore = pageBreak ? true : null });

    [Fact]
    public Task Undoing_a_title_page_lays_the_pages_out_as_before() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document =>
        {
            var style = document.Styles.Page.All.First();
            style.Header.Enabled = true;
            style.Header.Default.Replace([Paragraph(document, "Default")]);
            style.FirstPageDifferent = true;
            style.Header.First = new BlockContainer([Paragraph(document, "First")]);
            document.Body.Replace([Paragraph(document, "one"), Paragraph(document, "two", true), Paragraph(document, "three", true)]);
        });
        var services = scene.Services;
        var command = new FolioTitlePageCommands(services.GetRequiredService<IActiveFolioContext>(), services.GetRequiredService<PulseOffice.Documents.Editing.ITitlePages>(), new InitialForms(),
                services.GetRequiredService<PulseOffice.Documents.UI.StyleCatalog.IFolioStyleNames>(), services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
                services.GetRequiredService<PulseOffice.Documents.Editing.IStyleEditing>())
            .GetCommands().Single();
        string Headers(PulseOffice.Documents.Layout.Tree.DocumentLayout layout) =>
            string.Join("|", layout.Pages.Select(page => string.Join(",", page.Header?.Lines.Select(line => line.ParagraphId) ?? [])));
        scene.Editor.PlaceCaret(new PulseOffice.Documents.Editing.DocumentPosition(scene.Document.Body.Blocks[0].Id, 3), false);
        scene.Type("!");
        var before = Headers(scene.Editor.Layout);
        var point = scene.History.StatePoint;

        command.Execute(new CommandContext(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(4, scene.Editor.Layout.Pages.Count);
        scene.History.Undo();

        Assert.Same(point, scene.History.StatePoint);
        Assert.Equal("one!", scene.Paragraphs[0]);
        Assert.Equal(before, Headers(services.GetRequiredService<IDocumentLayoutEngine>().Layout(scene.Document)));
        Assert.Equal(before, Headers(scene.Editor.Layout));
    }, CancellationToken.None);

    private sealed class InitialForms : IFolioForms
    {
        public Task<IReadOnlyDictionary<string, object>?> AskAsync(string titleKey, string explanationKey, IReadOnlyList<FormField> fields, CancellationToken ct, double width = 460) =>
            Task.FromResult<IReadOnlyDictionary<string, object>?>(fields.ToDictionary(field => field.Key, field => field switch
            {
                CheckField check => (object)check.Initial,
                ChoiceField choice => choice.Initial,
                NumberField number => number.Initial,
                _ => string.Empty,
            }));
    }
}
