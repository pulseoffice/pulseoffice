using System.Text.Json.Nodes;
using PulseOffice.Scripting;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class LedgerScriptFormatter : IScriptValueFormatter
{
    public bool TryFormat(object value, out JsonNode? node)
    {
        switch (value)
        {
            case CellAddress address:
                node = JsonValue.Create(address.ToA1());
                return true;
            case CellRange range:
                node = JsonValue.Create(range.ToString());
                return true;
            case Worksheet sheet:
                node = JsonValue.Create(sheet.Name);
                return true;
            case Workbook:
                node = null;
                return true;
            case CellValue cell:
                node = cell.Kind switch
                {
                    ValueKind.Number => double.IsFinite(cell.AsNumber()) ? JsonValue.Create(cell.AsNumber()) : JsonValue.Create(cell.ToString()),
                    ValueKind.Boolean => JsonValue.Create(cell.AsBoolean()),
                    ValueKind.Empty => null,
                    _ => JsonValue.Create(cell.ToString()),
                };
                return true;
            default:
                node = null;
                return false;
        }
    }
}
