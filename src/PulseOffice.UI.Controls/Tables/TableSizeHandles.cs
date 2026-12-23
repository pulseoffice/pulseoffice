using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Tables;

internal sealed class TableSizeHandles
{
    public const double Thickness = 6;
    public const double KeyStep = 4;
    public const double MinimumSize = 4;
    public const double RestingOpacity = 0;
    public const double ActiveOpacity = 0.35;

    private readonly Canvas _layer;
    private readonly ITextCatalog _texts;
    private readonly Action<bool, int, double> _resize;
    private static readonly Avalonia.Controls.Templates.FuncControlTemplate<Thumb> Bar = new((thumb, _) =>
        new Border { [!Border.BackgroundProperty] = thumb[!TemplatedControl.BackgroundProperty] });

    private readonly List<Thumb> _handles = [];

    public TableSizeHandles(Canvas layer, ITextCatalog texts, Action<bool, int, double> resize)
    {
        _layer = layer;
        _texts = texts;
        _resize = resize;
    }

    public IReadOnlyList<Control> Handles => _handles;

    public void Place(Rect table, TableEdgeActions actions)
    {
        foreach (var handle in _handles) _layer.Children.Remove(handle);
        _handles.Clear();
        if (actions.ResizeColumn is not null)
            foreach (var line in actions.Grid.Columns)
                foreach (var (start, end) in Spans(line, table.Y, table.Bottom))
                    Add(true, line, new Rect(line.Position - Thickness / 2, start, Thickness, end - start));
        if (actions.ResizeRow is not null)
            foreach (var line in actions.Grid.Rows)
                foreach (var (start, end) in Spans(line, table.X, table.Right))
                    Add(false, line, new Rect(start, line.Position - Thickness / 2, end - start, Thickness));
    }

    private IEnumerable<(double Start, double End)> Spans(TableEdgeLine line, double start, double end) =>
        line.Segments.Count == 0
            ? [(start, end)]
            : line.Segments.Where(segment => segment.End - segment.Start >= 1).Select(segment => (segment.Start, segment.End));

    private void Add(bool column, TableEdgeLine line, Rect area)
    {
        var name = string.Format(CultureInfo.CurrentCulture,
            _texts[column ? "table.edge.columnWidth" : "table.edge.rowHeight"], line.Index + 1);
        var handle = new Thumb
        {
            Width = area.Width,
            Height = area.Height,
            Opacity = RestingOpacity,
            Focusable = true,
            IsTabStop = true,
            Cursor = new Cursor(column ? StandardCursorType.SizeWestEast : StandardCursorType.SizeNorthSouth),
            Tag = line,
            Template = Bar,
        }.Themed(Thumb.BackgroundProperty, Palette.Keys.BorderStrong);
        var dragging = false;
        handle.PointerEntered += (_, _) => handle.Opacity = ActiveOpacity;
        handle.PointerExited += (_, _) => handle.Opacity = handle.IsFocused || dragging ? ActiveOpacity : RestingOpacity;
        handle.GotFocus += (_, _) => handle.Opacity = ActiveOpacity;
        handle.LostFocus += (_, _) => handle.Opacity = handle.IsPointerOver || dragging ? ActiveOpacity : RestingOpacity;
        ToolTip.SetTip(handle, name);
        AutomationProperties.SetName(handle, name);
        Canvas.SetLeft(handle, area.X);
        Canvas.SetTop(handle, area.Y);
        var moved = 0.0;
        handle.DragStarted += (_, _) =>
        {
            moved = 0;
            dragging = true;
        };
        handle.DragDelta += (_, e) =>
        {
            var step = column ? e.Vector.X : e.Vector.Y;
            moved = Math.Max(MinimumSize - line.Size, moved + step);
            if (column) Canvas.SetLeft(handle, area.X + moved);
            else Canvas.SetTop(handle, area.Y + moved);
        };
        handle.DragCompleted += (_, _) =>
        {
            dragging = false;
            handle.Opacity = handle.IsPointerOver || handle.IsFocused ? ActiveOpacity : RestingOpacity;
            if (Math.Abs(moved) >= 1) _resize(column, line.Index, line.Size + moved);
            moved = 0;
        };
        handle.KeyDown += (_, e) =>
        {
            var delta = (column, e.Key) switch
            {
                (true, Key.Left) or (false, Key.Up) => -KeyStep,
                (true, Key.Right) or (false, Key.Down) => KeyStep,
                _ => 0,
            };
            if (delta == 0) return;
            _resize(column, line.Index, Math.Max(MinimumSize, line.Size + delta));
            e.Handled = true;
        };
        _handles.Add(handle);
        _layer.Children.Add(handle);
    }
}
