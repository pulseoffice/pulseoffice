using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Documents.UI.Editing;

public sealed record PageGeometry(DocumentSize Size, PageOrientation Orientation, Margins Margins, SectionColumns Columns);

public interface IFolioPageStyles
{
    PageStyle Current(FolioEditor editor);

    string Anchor(FolioEditor editor);

    PageGeometry Read(PageStyle style);

    bool Change(FolioEditor editor, Func<PageGeometry, PageGeometry> change, string description);
}

public sealed class FolioPageStyles(IBlockTree tree) : IFolioPageStyles
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<FolioEditor, CurrentStyle> _current = new();

    public PageStyle Current(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (_current.TryGetValue(editor, out var known) && known.Matches(editor)) return known.Style;
        var style = Resolve(editor);
        _current.AddOrUpdate(editor, new CurrentStyle(editor.Document, editor.Document.Revision, editor.Caret.ParagraphId, editor.Layout, editor.RegionPage, style));
        return style;
    }

    private sealed record CurrentStyle(TextDocument Document, long Revision, string ParagraphId, object Layout, int? RegionPage, PageStyle Style)
    {
        public bool Matches(FolioEditor editor) =>
            ReferenceEquals(Document, editor.Document) && Revision == editor.Document.Revision && ParagraphId == editor.Caret.ParagraphId
            && ReferenceEquals(Layout, editor.Layout) && RegionPage == editor.RegionPage;
    }

    private PageStyle Resolve(FolioEditor editor)
    {
        var sheet = editor.Document.Styles;
        if (RegionPageIndex(editor) is { } page) return sheet.Page.Find(editor.Layout.Pages[page].StyleName) ?? sheet.Page.All[0];
        var name = editor.Document.InitialPageStyle;
        foreach (var paragraph in tree.Paragraphs(editor.Document.Body))
        {
            if (paragraph.Content.PageStyleName is { } started && sheet.Page.Contains(started)) name = started;
            if (paragraph.Id == editor.Caret.ParagraphId) break;
        }
        return sheet.Page.Find(name) ?? sheet.Page.All[0];
    }

    public string Anchor(FolioEditor editor)
    {
        var blocks = tree.Paragraphs(editor.Document.Body).ToList();
        var anchor = blocks.FirstOrDefault()?.Id ?? editor.Caret.ParagraphId;
        var governing = RegionPageIndex(editor) is { } page && editor.Layout.Pages[page].Lines.FirstOrDefault() is { } line
            ? line.ParagraphId
            : editor.Caret.ParagraphId;
        foreach (var paragraph in blocks)
        {
            if (paragraph.Content.PageStyleName is not null) anchor = paragraph.Id;
            if (paragraph.Id == governing) break;
        }
        return anchor;
    }

    private static int? RegionPageIndex(FolioEditor editor)
    {
        var caret = editor.Caret.ParagraphId;
        var pages = editor.Layout.Pages;
        bool Shows(int index) => index >= 0 && index < pages.Count
            && (pages[index].Header?.Lines ?? []).Concat(pages[index].Footer?.Lines ?? []).Any(line => line.ParagraphId == caret);
        if (editor.RegionPage is { } entered && Shows(entered)) return entered;
        for (var index = 0; index < pages.Count; index++)
            if (Shows(index)) return index;
        return null;
    }

    public PageGeometry Read(PageStyle style) => new(style.Size, style.Orientation, style.Margins, style.Columns);

    public bool Change(FolioEditor editor, Func<PageGeometry, PageGeometry> change, string description)
    {
        if (editor.Gate.RefusesDocumentEdit()) return false;
        var style = Current(editor);
        var before = Read(style);
        var after = change(before);
        if (after == before) return false;
        var action = new DelegateAction(description, () => Write(editor, style, after), () => Write(editor, style, before));
        Write(editor, style, after);
        editor.History.Push(action);
        return true;
    }

    private void Write(FolioEditor editor, PageStyle style, PageGeometry geometry)
    {
        style.Size = geometry.Size;
        style.Orientation = geometry.Orientation;
        style.Margins = geometry.Margins;
        style.Columns = geometry.Columns;
        editor.Document.Raise();
    }
}
