using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxSheetCursor
{
    public SheetCursor Read(SheetView? view, FrozenPanes frozen)
    {
        if (view is null) return SheetCursor.Origin;
        var pane = view.GetFirstChild<Pane>();
        var topLeft = Address(frozen.IsFrozen ? pane?.TopLeftCell?.Value : view.TopLeftCell?.Value) ?? CellAddress.First;
        var selections = view.Elements<Selection>().ToList();
        var selection = selections.FirstOrDefault(item => pane?.ActivePane is { } activePane
                ? item.Pane?.Value == activePane.Value
                : item.Pane is null || item.Pane.Value == PaneValues.TopLeft)
            ?? selections.FirstOrDefault();
        var active = Address(selection?.ActiveCell?.Value) ?? CellAddress.First;
        var ranges = (selection?.SequenceOfReferences?.InnerText ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => CellRange.TryParseA1(text, out var range) ? range : (CellRange?)null)
            .OfType<CellRange>()
            .ToList();
        var chosen = ranges.FirstOrDefault(range => range.Contains(active), CellRange.Single(active));
        return new SheetCursor(active, chosen, topLeft)
        {
            Others = chosen.IsSingleCell && !ranges.Contains(chosen) ? [] : [.. ranges.Where(range => range != chosen)],
        };
    }

    private CellAddress? Address(string? text) =>
        text is { Length: > 0 } && CellAddress.TryParseA1(text, out var address) ? address : null;
}
