using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Styling;

public sealed record NamedStyleEdit(
    string Name,
    int Position,
    NamedCellStyle Before,
    NamedCellStyle After,
    IReadOnlyList<(Worksheet Sheet, CellAddress Address, int? Before, int After)> Cells);

public interface INamedStyleEditing
{
    NamedStyleEdit? Edit(Workbook workbook, string name, CellStyle look);

    void Apply(Workbook workbook, NamedStyleEdit edit);

    void Revert(Workbook workbook, NamedStyleEdit edit);
}

public sealed class NamedStyleEditing(ICellStyleDelta delta) : INamedStyleEditing
{
    public NamedStyleEdit? Edit(Workbook workbook, string name, CellStyle look)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(look);
        var catalog = workbook.NamedStyles;
        if (catalog.Find(name) is not { } before) return null;
        var position = catalog.IndexOf(before.Name);
        var family = Family(catalog, before.Name);
        var looksBefore = family.ToDictionary(entry => entry, entry => catalog.StyleOf(catalog.Find(entry)!), StringComparer.OrdinalIgnoreCase);
        if (looksBefore[before.Name] == look) return null;
        var inherited = catalog.InheritedStyleOf(before);
        var after = catalog.Define(before.Name, look, before.Parent, before.IsBuiltIn, before.Explicit | catalog.Layering.Differences(look, inherited));
        var looksAfter = family.ToDictionary(entry => entry, entry => catalog.StyleOf(catalog.Find(entry)!), StringComparer.OrdinalIgnoreCase);
        catalog.Restore(before.Name, before, position);
        var cells = new List<(Worksheet, CellAddress, int?, int)>();
        foreach (var sheet in workbook.Sheets)
            foreach (var (address, cell) in sheet.NonEmptyCells().ToList())
            {
                if (cell.StyleName is not { } used || !looksBefore.TryGetValue(used, out var old)) continue;
                var current = workbook.Styles.Get(sheet.StyleIdAt(address));
                var restyled = workbook.Styles.Intern(delta.Apply(old, looksAfter[used], current));
                cells.Add((sheet, address, sheet.OwnStyleAt(address), restyled));
            }
        return new NamedStyleEdit(before.Name, position, before, after, cells);
    }

    public void Apply(Workbook workbook, NamedStyleEdit edit)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(edit);
        workbook.NamedStyles.Restore(edit.Name, edit.After, edit.Position);
        foreach (var (sheet, address, _, after) in edit.Cells) sheet.SetStyle(address, after);
    }

    public void Revert(Workbook workbook, NamedStyleEdit edit)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(edit);
        workbook.NamedStyles.Restore(edit.Name, edit.Before, edit.Position);
        foreach (var (sheet, address, before, _) in edit.Cells) sheet.SetOwnStyle(address, before);
    }

    private static List<string> Family(NamedStyleCatalog catalog, string root)
    {
        var family = new List<string> { root };
        for (var index = 0; index < family.Count && family.Count <= catalog.All.Count; index++)
            family.AddRange(catalog.All.Where(entry => entry.Parent is { } parent && string.Equals(parent, family[index], StringComparison.OrdinalIgnoreCase)
                && !family.Contains(entry.Name, StringComparer.OrdinalIgnoreCase)).Select(entry => entry.Name));
        return family;
    }
}
