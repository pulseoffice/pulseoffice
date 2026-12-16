using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Controls;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioContentControlTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private sealed class AnsweringChoiceList(string? answer) : IFolioChoiceList
    {
        public Task<string?>? Offer(FolioEditor editor, IReadOnlyList<string> choices, string? current, bool acceptsTyped) => Task.FromResult(answer);
    }

    private FolioContentControls Controls(FolioScene scene, Dictionary<string, object> answer, IFolioChoiceList? choices = null) => new(
        new AnsweringForms(answer),
        scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
        null!,
        scene.Services.GetRequiredService<IFolioImages>(),
        scene.Services.GetRequiredService<FolioControlServices>(),
        Microsoft.Extensions.Logging.Abstractions.NullLogger<FolioContentControls>.Instance,
        choices ?? new AnsweringChoiceList(null));

    private ContentControlSpan Only(FolioScene scene) => Assert.Single(scene.Services.GetRequiredService<IContentControlCatalog>().All(scene.Document));

    private string Inside(FolioScene scene, ContentControlSpan span) => scene.Paragraphs[0][span.Start.Offset..span.End.Offset];

    [Fact]
    public Task IlSegnapostoSiSostituisceScrivendoESiAnnullaInUnPasso() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Nome: ");
        var controls = Controls(scene, new() { ["title"] = "Nome", ["tag"] = "nome", ["placeholder"] = "Scrivi qui" });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.PlainText, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("Nome: Scrivi qui", scene.Paragraphs[0]);
        Assert.Equal(("Nome", "nome", true), (Only(scene).Control.Title, Only(scene).Control.Tag, Only(scene).Control.ShowingPlaceholder));

        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 8), false);
        scene.Type("Ada");
        Assert.Equal("Nome: Ada", scene.Paragraphs[0]);
        Assert.Equal("Ada", Inside(scene, Only(scene)));
        Assert.False(Only(scene).Control.ShowingPlaceholder);

        scene.History.Undo();
        Assert.Equal("Nome: Scrivi qui", scene.Paragraphs[0]);
        Assert.True(Only(scene).Control.ShowingPlaceholder);
    }, CancellationToken.None);

    [Fact]
    public Task UnControlloInFondoAlDocumentoSiLasciaConFineInvioEFrecciaDestra() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("abc ");
        var controls = Controls(scene, new() { ["title"] = "Campo" });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.PlainText, CancellationToken.None).GetAwaiter().GetResult());
        scene.Type("XYZ");
        Assert.Equal("abc XYZ", scene.Paragraphs[0]);
        Assert.Equal("XYZ", Inside(scene, Only(scene)));
        Assert.False(Only(scene).Control.ShowingPlaceholder);

        scene.Press(Avalonia.Input.Key.End, Avalonia.Input.RawInputModifiers.Control);
        scene.Press(Avalonia.Input.Key.Enter);
        scene.Type("NEW");
        Assert.Equal(["abc XYZ", "NEW"], scene.Paragraphs);
        Assert.Equal("XYZ", Inside(scene, Only(scene)));

        scene.History.Undo();
        scene.History.Undo();
        scene.Editor.PlaceCaret(Only(scene).End, false);
        scene.Press(Avalonia.Input.Key.Right);
        scene.Type("!");
        Assert.Equal("abc XYZ!", scene.Paragraphs[0]);
        Assert.Equal("XYZ", Inside(scene, Only(scene)));
    }, CancellationToken.None);

    [Fact]
    public Task IlTestoSegnapostoNonEntraNelConteggioDelleParole() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Nome: ");
        var controls = Controls(scene, new() { ["title"] = "Nome", ["placeholder"] = "Scrivi qui" });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.PlainText, CancellationToken.None).GetAwaiter().GetResult());
        var counted = scene.Services.GetRequiredService<ICountedText>();
        var words = scene.Services.GetRequiredService<PulseOffice.Documents.Editing.IDocumentStatisticsCounter>();
        int Count() => words.Count(counted.Of(scene.Document, scene.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>())).Words;

        Assert.Equal(1, Count());
        scene.Type("Ada Rossi");
        Assert.Equal(3, Count());
    }, CancellationToken.None);

    [Fact]
    public Task IlClicCommutaLaCasellaMaNonInSolaLettura() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var controls = Controls(scene, new() { ["title"] = "Accetto" });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.CheckBox, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("☐", scene.Paragraphs[0]);
        var inside = new DocumentPosition(scene.Editor.Caret.ParagraphId, 0);
        Assert.True(controls.Activate(scene.Editor, inside));
        Assert.Equal("☒", scene.Paragraphs[0]);
        Assert.True(Only(scene).Control.Checked);

        scene.ReadOnly = true;
        Assert.False(controls.Activate(scene.Editor, inside));
        Assert.Equal("☒", scene.Paragraphs[0]);
        var commands = new FolioContentControlCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), controls).GetCommands().ToList();
        Assert.All(commands, command => Assert.False(command.EnabledWhen?.Invoke(Context) ?? true));
    }, CancellationToken.None);

    [Fact]
    public Task IlClicNonCommutaLaCasellaDiUnaSezioneProtettaConIlCursoreAltrove() => FolioScene.Session.Dispatch(() =>
    {
        var section = new PulseOffice.Documents.Blocks.SectionBlock("s1", "Chiusa", new PulseOffice.Documents.Blocks.BlockContainer([new PulseOffice.Documents.Blocks.ParagraphBlock("chiuso", string.Empty)]));
        var scene = new FolioScene(document => document.Body.Replace([new PulseOffice.Documents.Blocks.ParagraphBlock("libero", "libero"), section]));
        scene.Editor.PlaceCaret(new DocumentPosition("chiuso", 0), false);
        var controls = Controls(scene, new() { ["title"] = "Accetto" });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.CheckBox, CancellationToken.None).GetAwaiter().GetResult());
        section.Protected = true;
        scene.Editor.PlaceCaret(new DocumentPosition("libero", 2), false);

        Assert.False(controls.Activate(scene.Editor, new DocumentPosition("chiuso", 0)));
        Assert.False(Only(scene).Control.Checked);
    }, CancellationToken.None);

    [Fact]
    public Task IlContenutoBloccatoNonSiScriveNeSiCancella() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("fisso");
        scene.Editor.Select(new DocumentPosition(scene.Editor.Caret.ParagraphId, 0), new DocumentPosition(scene.Editor.Caret.ParagraphId, 5));
        var controls = Controls(scene, new() { ["contentLocked"] = true, ["controlLocked"] = true });
        Assert.True(controls.InsertAsync(scene.Editor, ContentControlKind.RichText, CancellationToken.None).GetAwaiter().GetResult());
        Assert.True(Only(scene).Control is { ContentLocked: true, ControlLocked: true });

        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 2), false);
        scene.Type("X");
        scene.Press(Avalonia.Input.Key.Back);
        Assert.Equal("fisso", scene.Paragraphs[0]);
        Assert.False(controls.Remove(scene.Editor));
        Assert.Single(scene.Services.GetRequiredService<IContentControlCatalog>().All(scene.Document));
    }, CancellationToken.None);

    [Fact]
    public Task LElencoSiSceglieDalSelettoreELaCancellazioneRiportaIlSegnaposto() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var items = new List<PulseOffice.UI.Controls.Forms.ChoiceItem> { new("Uno", "1"), new("Due", "2") };
        var insert = Controls(scene, new() { ["items"] = items, ["placeholder"] = "Scegli" });
        Assert.True(insert.InsertAsync(scene.Editor, ContentControlKind.DropDownList, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal([new ContentControlItem("Uno", "1"), new ContentControlItem("Due", "2")], Only(scene).Control.Items);

        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 1), false);
        Assert.True(Controls(scene, [], new AnsweringChoiceList("Due")).ChooseAsync(scene.Editor, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal("Due", scene.Paragraphs[0]);

        var plain = Controls(scene, new() { ["placeholder"] = "Vuoto" });
        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 3), false);
        scene.Type(" ");
        Assert.True(plain.InsertAsync(scene.Editor, ContentControlKind.RichText, CancellationToken.None).GetAwaiter().GetResult());
        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 5), false);
        scene.Type("ok");
        Assert.Equal("Due ok", scene.Paragraphs[0]);
        scene.Press(Avalonia.Input.Key.Back);
        scene.Press(Avalonia.Input.Key.Back);
        Assert.Equal("Due Vuoto", scene.Paragraphs[0]);
    }, CancellationToken.None);

    [Fact]
    public Task A_dropdown_offers_a_searchable_list_at_the_caret_and_the_choice_is_one_undo_step() => FolioScene.Session.Dispatch(async () =>
    {
        var scene = new FolioScene();
        var items = new List<PulseOffice.UI.Controls.Forms.ChoiceItem> { new("Uno", "1"), new("Due", "2"), new("Tre", "3") };
        Assert.True(Controls(scene, new() { ["items"] = items, ["placeholder"] = "Scegli" }).InsertAsync(scene.Editor, ContentControlKind.DropDownList, CancellationToken.None).GetAwaiter().GetResult());
        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 1), false);
        var host = new Avalonia.Controls.Border { Width = 200, Height = 100 };
        var window = new Avalonia.Controls.Window { Content = host };
        window.Show();
        var context = new PulseOffice.Documents.UI.ActiveFolioContext();
        context.Attach(new FolioTarget(scene.Editor, () => default, _ => { }, () => 1, () => Task.CompletedTask, () => Task.CompletedTask, () => Task.CompletedTask)
        {
            CaretPlace = () => new PulseOffice.UI.Controls.Formatting.ObjectPlace(host, new Avalonia.Rect(0, 0, 10, 16)),
        });
        var list = new FolioChoiceList(context, scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>());
        var controls = Controls(scene, [], list);

        var escaped = controls.ChooseAsync(scene.Editor, CancellationToken.None);
        Assert.True(list.Open!.HandleKey(Avalonia.Input.Key.Escape));
        Assert.False(await escaped);
        Assert.Equal("Scegli", scene.Paragraphs[0]);

        var choosing = controls.ChooseAsync(scene.Editor, CancellationToken.None);
        list.Open!.SearchBox!.Text = "tr";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(["Tre"], list.Open.Shown);
        Assert.True(list.Open.HandleKey(Avalonia.Input.Key.Enter));
        Assert.True(await choosing);
        Assert.Equal("Tre", scene.Paragraphs[0]);
        scene.Editor.History.Undo();
        Assert.Equal("Scegli", scene.Paragraphs[0]);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task A_combo_box_without_items_takes_typed_text_in_the_popup() => FolioScene.Session.Dispatch(async () =>
    {
        var scene = new FolioScene();
        Assert.True(Controls(scene, new() { ["items"] = new List<PulseOffice.UI.Controls.Forms.ChoiceItem>(), ["placeholder"] = "Scrivi" })
            .InsertAsync(scene.Editor, ContentControlKind.ComboBox, CancellationToken.None).GetAwaiter().GetResult());
        scene.Editor.PlaceCaret(new DocumentPosition(scene.Editor.Caret.ParagraphId, 1), false);
        var host = new Avalonia.Controls.Border { Width = 200, Height = 100 };
        var window = new Avalonia.Controls.Window { Content = host };
        window.Show();
        var context = new PulseOffice.Documents.UI.ActiveFolioContext();
        context.Attach(new FolioTarget(scene.Editor, () => default, _ => { }, () => 1, () => Task.CompletedTask, () => Task.CompletedTask, () => Task.CompletedTask)
        {
            CaretPlace = () => new PulseOffice.UI.Controls.Formatting.ObjectPlace(host, new Avalonia.Rect(0, 0, 10, 16)),
        });
        var list = new FolioChoiceList(context, scene.Services.GetRequiredService<PulseOffice.Localization.ITextCatalog>());

        var choosing = Controls(scene, [], list).ChooseAsync(scene.Editor, CancellationToken.None);
        list.Open!.SearchBox!.Text = "Libero";
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(list.Open.HandleKey(Avalonia.Input.Key.Enter));
        Assert.True(await choosing);
        Assert.Equal("Libero", scene.Paragraphs[0]);
        window.Close();
    }, CancellationToken.None);
}
