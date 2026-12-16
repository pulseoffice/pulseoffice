using Avalonia;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Documents.UI.Canvas;

public sealed class FolioTableEdges(FolioEditor editor, FolioCanvas canvas, ITableEdgeChrome chrome)
{
    public ITableEdgeChrome Chrome => chrome;

    public void Attach()
    {
        editor.Changed += (_, _) => Refresh();
        canvas.LayoutUpdated += (_, _) => Refresh();
        canvas.DetachedFromVisualTree += (_, _) => chrome.Hide();
    }

    public Rect? TableBounds(string tableId)
    {
        var layout = editor.DisplayLayout;
        for (var index = Math.Min(layout.Pages.Count, canvas.Slots.Count) - 1; index >= 0; index--)
        {
            if (layout.Pages[index].Tables.LastOrDefault(box => box.TableId == tableId) is not { } box) continue;
            var slot = canvas.Slots[index];
            return new Rect(slot.X + box.Bounds.X * canvas.Scale, slot.Y + box.Bounds.Y * canvas.Scale, box.Bounds.Width * canvas.Scale, box.Bounds.Height * canvas.Scale);
        }
        return null;
    }

    public void Refresh()
    {
        if (editor.ReadOnly() || editor.SelectedObjectId is not null || !canvas.IsEffectivelyVisible
            || editor.TableAt() is not { } at || TableBounds(at.Table.Id) is not { } bounds)
        {
            chrome.Hide();
            return;
        }
        if (chrome.IsShown && chrome.Table == bounds) return;
        var id = at.Table.Id;
        chrome.Show(canvas, bounds, new TableEdgeActions(() => Add(id, true), () => Add(id, false)));
    }

    public void Add(string tableId, bool row)
    {
        if (editor.ReadOnly() || editor.TableAt() is not { } at || at.Table.Id != tableId) return;
        var table = at.Table;
        if (row) editor.Tables.Editing.InsertRow(editor.Document, editor.History, at.At with { Row = table.Rows.Count - 1 }, true);
        else editor.Tables.Editing.InsertColumn(editor.Document, editor.History, at.At with { Column = table.ColumnCount - 1 }, true);
        editor.Normalize();
        editor.Select(editor.Anchor, editor.Caret);
    }
}
