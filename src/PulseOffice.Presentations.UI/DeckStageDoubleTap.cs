using Avalonia.Controls;
using Avalonia.Input;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckStageDoubleTap(
    DeckViewState state, DeckActions actions, SlideView canvas, DeckTextEditing text, DeckShapeTextEditing shapes,
    Func<PulseOffice.UI.Controls.Formatting.IChartPartFocus?> chartParts,
    Func<ObjectDialogs.IDeckObjectEditing?> objectEditing,
    Func<IDeckFileInsertion?> files)
{
    public void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (state.Current is null) return;
        if (e.Source is Control pressed && text.InEditor(pressed)) return;

        var point = e.GetPosition(canvas);
        var top = canvas.ElementAt(point);
        if (top is ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject } shapeElement && !actions.IsReadOnly)
        {
            shapes.BeginShapeText(shapeElement, null);
            e.Handled = true;
            return;
        }

        if (top is ObjectElement placed)
        {
            if (placed.Content is PulseOffice.Charts.ChartDefinition chart) chartParts()?.Point(chart, canvas.BoundsOf(placed), point);
            if (!actions.IsReadOnly && objectEditing()?.TryEditSelection() == true) e.Handled = true;
            return;
        }

        if (top is TextElement { Text.Role: PulseOffice.Text.Rich.PlaceholderRole.Picture } picture)
        {
            if (!actions.IsReadOnly && files() is { } insertion)
            {
                canvas.SelectedElement = picture;
                state.Selected = picture;
                _ = insertion.InsertImageAsync(CancellationToken.None);
            }
            e.Handled = true;
            return;
        }

        if (top is TextElement element) text.BeginEdit(element);
    }
}
