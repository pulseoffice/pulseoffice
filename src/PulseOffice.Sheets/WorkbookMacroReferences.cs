using PulseOffice.Document.Forms;

namespace PulseOffice.Sheets;

public sealed class WorkbookMacroReferences(Workbook workbook) : IMacroReferences
{
    public Action? Rename(string from, string to)
    {
        var undo = new MacroReferenceUndo();
        foreach (var sheet in workbook.Sheets)
        {
            foreach (var (kind, macro) in sheet.Events.All.ToList())
            {
                if (!MacroReferenceNames.Refers(macro, from)) continue;
                sheet.Events.Bind(kind, to);
                undo.Add(() => sheet.Events.Bind(kind, macro));
            }
            for (var i = 0; i < sheet.Objects.Count; i++)
            {
                var placed = sheet.Objects[i];
                if (placed.Content is not FormControlObject control
                    || MacroReferenceNames.Renamed(control.Properties, from, to) is not { } properties) continue;
                sheet.Objects[i] = placed with { Content = control with { Properties = properties } };
                undo.Add(() => Restore(sheet, placed));
            }
        }
        return undo.Build();
    }

    private static void Restore(Worksheet sheet, PlacedObject original)
    {
        var index = sheet.Objects.FindIndex(item => item.Id == original.Id);
        if (index >= 0) sheet.Objects[index] = original;
    }
}
