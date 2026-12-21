using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Exchange;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioRangeLinks : IRangeLinkHost
{
    int Apply(FolioEditor editor, IReadOnlyList<RangeLinkReading> readings);

    void Relink(FolioEditor editor, IReadOnlyDictionary<string, SheetRangeLink?> links);
}

public sealed class FolioRangeLinks(ITableRangeLinks tables, IFolioRangeTables rangeTables, IRangePictures pictures, IFolioObjectEditing objects, IBlockTree tree) : IFolioRangeLinks
{
    private const string TablePrefix = "t:";
    private const string PicturePrefix = "p:";
    private const string Step = "range-link-update";

    public ModuleKind Module => ModuleKind.Documents;

    public string UpdateCommand => "folio.tools.updateLinks";

    public IReadOnlyList<LinkedRange> Links(object model) => model is not TextDocument document ? [] :
    [
        .. tables.Linked(document).Select(table => new LinkedRange(TablePrefix + table.Id, table.RangeLink!, RangeLinkForm.Table)),
        .. document.Objects.All.Where(item => item.Content is EmbeddedContent { Value.RangeLink: not null })
            .Select(item => new LinkedRange(PicturePrefix + item.Id, Embedded(item).RangeLink!, RangeLinkForm.Picture)),
    ];

    public bool CanRefresh(OpenDocument document, LinkedRange range)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(range);
        if (document.View is not FolioView view || view.Editor.ReadOnly()) return false;
        if (!view.IsKeyboardFocusWithin) return true;
        return range.Form == RangeLinkForm.Picture
            ? view.Editor.SelectedObjectId != range.Id[PicturePrefix.Length..]
            : tables.Linked(view.Editor.Document).FirstOrDefault(table => TablePrefix + table.Id == range.Id) is { } table
              && !table.Rows.SelectMany(row => row.Cells).Any(cell => tree.Locate(cell.Content, view.Editor.Caret.ParagraphId) is not null);
    }

    public void Apply(OpenDocument document, IReadOnlyList<RangeLinkReading> readings)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.View is FolioView view) Apply(view.Editor, readings);
    }

    public int Apply(FolioEditor editor, IReadOnlyList<RangeLinkReading> readings)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(readings);
        var fresh = readings.Where(reading => reading.Grid is not null)
            .Select(reading => (Id: reading.Range.Id[TablePrefix.Length..], Fragment: rangeTables.Table(reading.Grid!, reading.Link)))
            .Where(entry => entry.Fragment is not null).ToList();
        var contents = new Dictionary<string, EmbeddedObject>(StringComparer.Ordinal);
        var sizes = new Dictionary<string, DocumentSize>(StringComparer.Ordinal);
        foreach (var reading in readings.Where(reading => reading.Picture is not null))
        {
            var id = reading.Range.Id[PicturePrefix.Length..];
            if (editor.Document.Objects.Find(id) is not { Content: EmbeddedContent { Value: var current } } item || pictures.Refreshed(current, reading) is not { } updated) continue;
            contents[id] = updated;
            sizes[id] = pictures.Shown(item.Size, current, updated);
        }
        if (fresh.Count == 0 && contents.Count == 0) return 0;
        using (editor.History.BeginTransaction(Step))
        {
            if (fresh.Count > 0)
                editor.Change(() =>
                {
                    foreach (var (id, fragment) in fresh) tables.Refresh(editor.Document, editor.History, id, fragment!);
                });
            if (contents.Count > 0) objects.ReplaceContents(editor, contents, sizes);
        }
        return fresh.Count + contents.Count;
    }

    public void Relink(FolioEditor editor, IReadOnlyDictionary<string, SheetRangeLink?> links)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(links);
        using (editor.History.BeginTransaction(links.Values.Any(link => link is not null) ? "range-link-source" : "range-link-break"))
        {
            var linkedTables = links.Where(entry => entry.Key.StartsWith(TablePrefix, StringComparison.Ordinal)).ToList();
            if (linkedTables.Count > 0)
                editor.Change(() =>
                {
                    foreach (var (id, link) in linkedTables) tables.Relink(editor.Document, editor.History, id[TablePrefix.Length..], link);
                });
            var contents = links.Where(entry => entry.Key.StartsWith(PicturePrefix, StringComparison.Ordinal))
                .Select(entry => (Item: editor.Document.Objects.Find(entry.Key[PicturePrefix.Length..]), entry.Value))
                .Where(entry => entry.Item?.Content is EmbeddedContent)
                .ToDictionary(entry => entry.Item!.Id, entry => Embedded(entry.Item!) with { RangeLink = entry.Value }, StringComparer.Ordinal);
            if (contents.Count > 0) objects.ReplaceContents(editor, contents);
        }
    }

    private EmbeddedObject Embedded(AnchoredObject item) => ((EmbeddedContent)item.Content).Value;
}
