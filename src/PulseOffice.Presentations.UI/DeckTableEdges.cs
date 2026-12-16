using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckTableEdges(DeckViewState state, ITableStructure structure, ITableEdgeChrome chrome)
{
    public ITableEdgeChrome Chrome => chrome;

    public void Attach()
    {
        state.Canvas.SelectionChanged += (_, _) => Refresh();
        state.Canvas.LayoutUpdated += (_, _) => Refresh();
        state.Canvas.DetachedFromVisualTree += (_, _) => chrome.Hide();
    }

    public void Refresh()
    {
        if (state.Actions.IsReadOnly || state.Mode != DeckViewMode.Normal || !state.Canvas.IsEffectivelyVisible
            || state.Current is not { } slide || state.Selected is null
            || slide.Find(state.Selected.Id) is not ObjectElement { Content: DataTableObject } element)
        {
            chrome.Hide();
            return;
        }
        var bounds = state.Canvas.BoundsOf(element);
        if (chrome.IsShown && chrome.Table == bounds) return;
        var id = element.Id;
        chrome.Show(state.Canvas, bounds, new TableEdgeActions(() => Add(slide, id, true), () => Add(slide, id, false)));
    }

    public void Add(Slide slide, string id, bool row)
    {
        if (state.Actions.IsReadOnly || slide.Find(id) is not ObjectElement { Content: DataTableObject }) return;
        state.Actions.EditTable(slide, id, table => row
            ? structure.InsertRow(table, table.Snapshot.Rows.Count)
            : structure.InsertColumn(table, table.Snapshot.Columns.Count,
                new DataColumn($"{state.Texts["deck.table.column"]} {table.Snapshot.Columns.Count + 1}", DataValueKind.Text)));
    }
}
