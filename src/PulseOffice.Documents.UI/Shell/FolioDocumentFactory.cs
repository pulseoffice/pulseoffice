using PulseOffice.Document.Commands;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Modules;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Shell;

public interface IFolioDocumentFactory
{
    OpenDocument CreateEmpty();

    OpenDocument CreateFrom(TextDocument document, string title);

    FolioPreparation Prepare(TextDocument document, IProgress<double> progress, CancellationToken ct);

    OpenDocument CreateFrom(FolioPreparation prepared, string title);
}

public sealed class FolioDocumentFactory(
    ITextDocumentFactory documents, FolioEditingServices editing, IFolioWordTally words, Func<FolioViewServices> views, PulseOffice.Localization.IInterfaceCulture culture, INewDocumentNames names,
    IFolioProgressivePlan? progressive = null, IFolioFieldRefresh? fieldRefresh = null, IBlankDocumentModel<TextDocument>? blank = null) : IFolioDocumentFactory, IDocumentViewSource
{
    public ModuleKind Module => ModuleKind.Documents;

    public OpenDocument? CreateSecondView(OpenDocument document, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(title);
        if (document.Model is not TextDocument text) return null;
        OpenDocument? open = null;
        var editor = new FolioEditor(text, document.History, editing, () => open?.IsReadOnly == true);
        open = document.CreateWindow(new FolioView(editor, views()), title);
        return open;
    }

    public OpenDocument CreateEmpty()
    {
        var document = blank?.Create() ?? documents.Create();
        if (document.Styles.DefaultCharacter.Language is null)
            document.Styles.DefaultCharacter = document.Styles.DefaultCharacter with { Language = culture.Culture.Name };
        return CreateFrom(document, names.Next(ModuleIdentity.Documents.BrandName));
    }

    public OpenDocument CreateFrom(TextDocument document, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        Settle(document);
        return Open(document, title, (history, readOnly) => new FolioEditor(document, history, editing, readOnly));
    }

    public FolioPreparation Prepare(TextDocument document, IProgress<double> progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        Settle(document);
        editing.Assist.Learn(document);
        ct.ThrowIfCancellationRequested();
        if (document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().FirstOrDefault() is { } first)
            words.Words(document, editing.Order.StoryOf(document, first.Id));
        ct.ThrowIfCancellationRequested();
        var engine = editing.Engines();
        if (progressive?.Head(document) is { } head)
        {
            var whole = document.Clone();
            var background = editing.Engines();
            var pending = new FolioProgressiveLayout(observer => background.Layout(whole, observer));
            return new FolioPreparation(document, engine, engine.Layout(head, new PaginationObserver(progress, ct)), pending);
        }
        return new FolioPreparation(document, engine, engine.Layout(document, new PaginationObserver(progress, ct)));
    }

    public OpenDocument CreateFrom(FolioPreparation prepared, string title)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        FolioEditor? editor = null;
        var open = Open(prepared.Document, title, (history, readOnly) => editor = new FolioEditor(prepared, history, editing,
            () => readOnly() || prepared.Pending is { IsPending: true }));
        if (prepared.Pending is { } pending && editor is { } shown) Follow(pending, shown);
        return open;
    }

    private static void Follow(IFolioProgressiveLayout pending, FolioEditor editor)
    {
        pending.Advanced += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(editor.Refresh);
        pending.Completed.ContinueWith(task =>
        {
            if (task.IsCompletedSuccessfully) Avalonia.Threading.Dispatcher.UIThread.Post(() => editor.Adopt(task.Result));
        }, TaskScheduler.Default);
    }

    private void Settle(TextDocument document)
    {
        fieldRefresh?.RefreshClocks(document);
        if (string.IsNullOrEmpty(document.Language)) document.Language = document.Styles.DefaultCharacter.Language ?? culture.Culture.Name;
        if (!document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().Any())
            document.Body.Add(new PulseOffice.Documents.Blocks.ParagraphBlock(document.NextId("p"), string.Empty, PulseOffice.Documents.Styles.DefaultStyleNames.Standard));
    }

    private OpenDocument Open(TextDocument document, string title, Func<UndoStack, Func<bool>, FolioEditor> editorOf)
    {
        var history = new UndoStack();
        OpenDocument? open = null;
        var editor = editorOf(history, () => open?.IsReadOnly == true);
        open = new OpenDocument(ModuleKind.Documents, title, new FolioView(editor, views()), history) { Model = document };
        return open;
    }
}
