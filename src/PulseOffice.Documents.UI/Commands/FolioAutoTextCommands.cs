using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed record AutoTextFolder(string Path);

public sealed record AutoTextEntry(string Name, string? Category);

public interface IAutoTextLibrary
{
    IReadOnlyList<string> Names { get; }

    IReadOnlyList<AutoTextEntry> Entries { get; }

    bool Save(string name, DocumentFragment fragment);

    bool Save(string name, DocumentFragment fragment, string? category);

    DocumentFragment? Load(string name);

    bool Delete(string name);

    bool Rename(string name, string newName, string? category);
}

public sealed class AutoTextLibrary(AutoTextFolder folder, ITextDocumentFormatRegistry formats, ITextDocumentFactory documents, IDocumentClipboard clipboard, ISubdocuments whole, PulseOffice.Platform.IAtomicFileWriter files)
    : IAutoTextLibrary
{
    private const string Extension = ".odt";

    public IReadOnlyList<string> Names => [.. Entries.Select(entry => entry.Name)];

    public IReadOnlyList<AutoTextEntry> Entries =>
        Directory.Exists(folder.Path)
            ? [.. Directory.EnumerateFiles(folder.Path, "*" + Extension, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1 })
                .Select(file => new AutoTextEntry(System.IO.Path.GetFileNameWithoutExtension(file), Category(file)))
                .OrderBy(entry => entry.Category ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)]
            : [];

    public bool Save(string name, DocumentFragment fragment) => Save(name, fragment, null);

    public bool Save(string name, DocumentFragment fragment, string? category)
    {
        if (Target(name, category) is not { } path || formats.WriterFor(path) is not { } writer) return false;
        var document = documents.Create();
        var first = document.Body.Blocks.OfType<Blocks.ParagraphBlock>().First();
        clipboard.Paste(document, new Document.Commands.UndoStack(), new DocumentPosition(first.Id, 0), fragment);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        if (!files.Replace(path, stream => writer.Write(document, stream), written => written.Succeeded).Succeeded) return false;
        if (Existing(name) is { } previous && previous != path) System.IO.File.Delete(previous);
        return true;
    }

    public DocumentFragment? Load(string name)
    {
        if (Existing(name) is not { } path) return null;
        using var stream = System.IO.File.OpenRead(path);
        return formats.Read(path, stream) is { Succeeded: true, Value: { } document } ? whole.Whole(document) : null;
    }

    public bool Delete(string name)
    {
        if (Existing(name) is not { } path) return false;
        System.IO.File.Delete(path);
        return true;
    }

    public bool Rename(string name, string newName, string? category)
    {
        if (Existing(name) is not { } path || Target(newName, category) is not { } target) return false;
        if (path == target) return true;
        if (System.IO.File.Exists(target) || (!string.Equals(name, newName, StringComparison.CurrentCultureIgnoreCase) && Existing(newName) is not null)) return false;
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(target)!);
        System.IO.File.Move(path, target);
        return true;
    }

    private string? Category(string file)
    {
        var parent = System.IO.Path.GetDirectoryName(file);
        return parent is null || System.IO.Path.GetFullPath(parent) == System.IO.Path.GetFullPath(folder.Path) ? null : System.IO.Path.GetFileName(parent);
    }

    private string? Existing(string name)
    {
        var clean = Clean(name);
        if (clean.Length == 0 || !Directory.Exists(folder.Path)) return null;
        return Directory.EnumerateFiles(folder.Path, "*" + Extension, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1 })
            .FirstOrDefault(file => string.Equals(System.IO.Path.GetFileNameWithoutExtension(file), clean, StringComparison.CurrentCultureIgnoreCase));
    }

    private string? Target(string name, string? category)
    {
        var clean = Clean(name);
        if (clean.Length == 0) return null;
        var group = Clean(category ?? string.Empty);
        return group.Length == 0
            ? System.IO.Path.Combine(folder.Path, clean + Extension)
            : System.IO.Path.Combine(folder.Path, group, clean + Extension);
    }

    private static string Clean(string name) => string.Concat(name.Split(System.IO.Path.GetInvalidFileNameChars())).Trim().TrimStart('.');
}

public sealed class FolioAutoTextCommands(
    IActiveFolioContext context,
    IAutoTextLibrary library,
    IListPanels panels,
    PulseOffice.Documents.UI.Panels.FolioAutoTextSource source,
    IStatusBarService status,
    ITextCatalog texts) : FolioCommandSet(context)
{
    public const string PageKey = "autoText";

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.tools.autoText") with
        {
            DefaultGesture = "Ctrl+F3",
            Surface = CommandSurface.Advanced,
            Execute = (_, _) =>
            {
                panels.Show(PageKey, () => source);
                return Task.CompletedTask;
            },
        },
        Action(Editing("folio.tools.autoTextExpand") with { DefaultGesture = "Ctrl+Shift+F3", Surface = CommandSurface.Advanced }, Expand),
    ];

    private void Expand(FolioEditor editor)
    {
        var caret = editor.Caret;
        var text = editor.TextOf(caret.ParagraphId) ?? string.Empty;
        var start = caret.Offset;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;
        if (start == caret.Offset)
        {
            status.Report(texts["folio.autotext.noWord"], NotificationSeverity.Warning);
            return;
        }
        var word = text[start..caret.Offset];
        var name = library.Names.FirstOrDefault(candidate => string.Equals(candidate, word, StringComparison.CurrentCultureIgnoreCase));
        if (name is null || library.Load(name) is not { } fragment)
        {
            status.Report(texts.Format("folio.autotext.unknown", word), NotificationSeverity.Warning);
            return;
        }
        using (editor.History.BeginTransaction("autotext"))
        {
            editor.Select(new DocumentPosition(caret.ParagraphId, start), caret);
            editor.Paste(fragment);
        }
    }
}
