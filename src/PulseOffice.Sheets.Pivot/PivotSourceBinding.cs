namespace PulseOffice.Sheets.Pivot;

public interface IPivotSourceBinding
{
    PivotDefinition Bind(Workbook workbook, PivotDefinition definition);
}

public sealed class PivotSourceBinding : IPivotSourceBinding
{
    public PivotDefinition Bind(Workbook workbook, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.IsExternal || definition.SourceTable is not { } name || workbook.DatabaseRanges.Find(name) is not { } table) return definition;
        if (table.SheetIndex < 0 || table.SheetIndex >= workbook.Sheets.Count) return definition;
        var sheet = workbook.Sheets[table.SheetIndex].Name;
        var range = table.RangeWithoutTotals;
        return definition.SourceRange == range && string.Equals(definition.SourceSheet, sheet, StringComparison.Ordinal) && string.Equals(definition.SourceTable, table.Name, StringComparison.Ordinal)
            ? definition
            : definition with { SourceSheet = sheet, SourceRange = range, SourceTable = table.Name };
    }
}
