using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class NamedStyleEditingTests
{
    private readonly INamedStyleEditing _editing = new NamedStyleEditing(new CellStyleDelta());

    private static (Workbook Workbook, Worksheet Sheet) Sample()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("S");
        var look = CellStyle.Default with { BackgroundHex = "#FFFF00" };
        workbook.NamedStyles.Define("Note", look);
        workbook.NamedStyles.Define("Child", look with { Indent = 2 }, parent: "Note", explicitProperties: CellStyleProperties.Indent);
        foreach (var (address, name, own) in new[] { (CellAddress.First, "Note", look), (new CellAddress(1, 0), "Child", look with { Indent = 2, WrapText = true }) })
        {
            sheet.SetValue(address, CellValue.Text("x"));
            sheet.SetStyle(address, workbook.Styles.Intern(own));
            sheet.SetStyleName(address, name);
        }
        return (workbook, sheet);
    }

    [Fact]
    public void Editing_a_style_restyles_its_cells_and_its_children_keeping_direct_formatting()
    {
        var (workbook, sheet) = Sample();
        var edit = _editing.Edit(workbook, "note", CellStyle.Default with { BackgroundHex = "#00FF00" })!;

        _editing.Apply(workbook, edit);

        Assert.Equal("#00FF00", workbook.NamedStyles.StyleOf(workbook.NamedStyles.Find("Note")!).BackgroundHex);
        Assert.Equal("#00FF00", workbook.Styles.Get(sheet.StyleIdAt(CellAddress.First)).BackgroundHex);
        var child = workbook.Styles.Get(sheet.StyleIdAt(new CellAddress(1, 0)));
        Assert.Equal(("#00FF00", 2, true), (child.BackgroundHex, child.Indent, child.WrapText));
    }

    [Fact]
    public void Reverting_restores_the_definition_and_the_cells()
    {
        var (workbook, sheet) = Sample();
        var before = sheet.StyleIdAt(CellAddress.First);
        var edit = _editing.Edit(workbook, "Note", CellStyle.Default with { BackgroundHex = "#00FF00" })!;

        _editing.Apply(workbook, edit);
        _editing.Revert(workbook, edit);

        Assert.Equal("#FFFF00", workbook.NamedStyles.StyleOf(workbook.NamedStyles.Find("Note")!).BackgroundHex);
        Assert.Equal(before, sheet.StyleIdAt(CellAddress.First));
    }

    [Fact]
    public void An_unchanged_look_or_unknown_style_is_no_edit()
    {
        var (workbook, _) = Sample();

        Assert.Null(_editing.Edit(workbook, "Note", CellStyle.Default with { BackgroundHex = "#FFFF00" }));
        Assert.Null(_editing.Edit(workbook, "Missing", CellStyle.Default));
    }
}
