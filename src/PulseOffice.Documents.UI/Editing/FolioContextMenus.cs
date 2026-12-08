using Avalonia.Controls;
using PulseOffice.Documents.Editing;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioContextMenus
{
    string RootFor(FolioEditor editor);

    bool Open(FolioEditor editor, Control host, Action? closed);

    bool IsMenuKey(Avalonia.Input.KeyEventArgs e);

    bool OpenAt(FolioEditor editor, Control host, Avalonia.Rect anchor, Action? closed);

    IReadOnlyList<ContextMenuChoice> Corrections(FolioEditor editor);

    bool OpenRegion(bool header, Control host, Avalonia.Rect anchor, IReadOnlyList<ContextMenuChoice> leading);
}

public sealed class FolioContextMenus(IContextMenuFactory menus, ITableEditing tables, IContextMenuKey key, IFolioProofing proofing,
    PulseOffice.Text.Spelling.IUserDictionary words, PulseOffice.Localization.ITextCatalog texts) : IFolioContextMenus
{
    public const string TextRoot = "foliotext";

    public const string CellRoot = "foliocell";

    public const string LinkRoot = "foliolink";

    public const string ObjectRoot = "folioobject";

    public const string HeaderRoot = "folioheader";

    public const string FooterRoot = "foliofooter";

    public bool OpenRegion(bool header, Control host, Avalonia.Rect anchor, IReadOnlyList<ContextMenuChoice> leading) =>
        menus.OpenAt(header ? HeaderRoot : FooterRoot, host, anchor, null, leading);

    public string RootFor(FolioEditor editor) =>
        editor.SelectedObjectId is not null ? ObjectRoot
        : editor.EffectiveRun().Hyperlink is { Length: > 0 } ? LinkRoot
        : tables.Locate(editor.Document, editor.Caret.ParagraphId) is null ? TextRoot : CellRoot;

    public bool Open(FolioEditor editor, Control host, Action? closed) => menus.Open(RootFor(editor), host, closed, Corrections(editor));

    public bool IsMenuKey(Avalonia.Input.KeyEventArgs e) => key.Matches(e);

    public bool OpenAt(FolioEditor editor, Control host, Avalonia.Rect anchor, Action? closed) => menus.OpenAt(RootFor(editor), host, anchor, closed, Corrections(editor));

    public IReadOnlyList<ContextMenuChoice> Corrections(FolioEditor editor)
    {
        if (editor.SelectedObjectId is not null || editor.ReadOnly()) return [];
        var caret = editor.Caret;
        if (editor.ContentOf(caret.ParagraphId) is not { } content) return [];
        var mark = proofing.Marks(editor.Document, caret.ParagraphId, content, always: true)
            .FirstOrDefault(candidate => candidate.Start <= caret.Offset && caret.Offset <= candidate.Start + candidate.Length);
        if (mark is null) return [];
        var range = DocumentRange.In(caret.ParagraphId, mark.Start, mark.Start + mark.Length);
        var choices = proofing.Suggestions(mark, content.Text).Take(MaximumCorrections)
            .Select(suggestion => new ContextMenuChoice(suggestion, () => editor.Replace(range, suggestion))).ToList();
        if (!mark.Grammar && content.Text.Substring(mark.Start, mark.Length).Trim() is { Length: > 0 } word)
            choices.Add(new ContextMenuChoice(texts["spelling.prompt.learn"], () => words.Add(word)));
        return choices;
    }

    private const int MaximumCorrections = 6;
}
