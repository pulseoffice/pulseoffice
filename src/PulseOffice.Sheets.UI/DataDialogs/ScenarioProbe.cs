using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed record ScenarioChoice(IReadOnlyList<Dialogs.ScenarioRow> Rows);

public interface IScenarioProbe
{
    CellRange? Read(string text);

    IReadOnlyList<IReadOnlyList<SketchCell>> Sketch(Dialogs.ScenarioRow row);
}

public sealed class SheetScenarioProbe(Dialogs.ISheetReferenceReader reader, ISketchCells cells, Workbook workbook, int sheetIndex) : IScenarioProbe
{
    public CellRange? Read(string text) => reader.ReadLocal(workbook, text ?? string.Empty, sheetIndex, Dialogs.ReferenceShape.Range);

    public IReadOnlyList<IReadOnlyList<SketchCell>> Sketch(Dialogs.ScenarioRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Existing is not { } scenario) return cells.Read(workbook.Sheets[sheetIndex], row.Range, false);
        var shown = new List<IReadOnlyList<SketchCell>>();
        for (var r = row.Range.Start.Row; r <= Math.Min(row.Range.End.Row, row.Range.Start.Row + SketchCells.Rows - 1); r++)
        {
            var line = new List<SketchCell>();
            for (var c = row.Range.Start.Column; c <= Math.Min(row.Range.End.Column, row.Range.Start.Column + SketchCells.Columns - 1); c++)
            {
                var address = new CellAddress(r, c);
                line.Add(scenario.Values.TryGetValue(address, out var value)
                    ? cells.Cell(value, marked: !value.Equals(workbook.Sheets[sheetIndex][address].Value))
                    : new SketchCell(string.Empty));
            }

            shown.Add(line);
        }

        return shown;
    }
}
