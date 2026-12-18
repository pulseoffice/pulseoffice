using PulseOffice.Document.Commands;
using PulseOffice.Document.Forms;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class MacroRenameBindingsTests
{
    [Fact]
    public void Renaming_a_macro_rebinds_sheet_events_and_controls_in_one_undo_step()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        workbook.Macros.Store(new DocumentMacro("Old", MacroLanguage.JavaScript, "1"));
        sheet.Events.Bind(SheetEventKind.ContentChanged, "Old");
        sheet.Events.Bind(SheetEventKind.Activated, "Other");
        sheet.Objects.Add(new PlacedObject
        {
            Id = "b",
            Content = new FormControlObject { Id = "b", ControlKind = FormControlKind.PushButton, Properties = new FormControlProperties().Bind(FormControlEvent.Clicked, "Standard.Module1.Old") },
            Anchor = new CellAddress(0, 0),
        });
        var history = new UndoStack();
        var library = new RecordedMacroLibrary(workbook.Macros, history, "macro", new WorkbookMacroReferences(workbook));

        Assert.True(library.Rename("Old", new DocumentMacro("New", MacroLanguage.JavaScript, "1")));

        Assert.Equal("New", sheet.Events.For(SheetEventKind.ContentChanged));
        Assert.Equal("Other", sheet.Events.For(SheetEventKind.Activated));
        Assert.Equal("New", Clicked(sheet));
        Assert.Single(history.DoneDescriptions);

        history.Undo();
        Assert.Equal("Old", sheet.Events.For(SheetEventKind.ContentChanged));
        Assert.Equal("Standard.Module1.Old", Clicked(sheet));
        Assert.NotNull(workbook.Macros.Find("Old"));

        history.Redo();
        Assert.Equal("New", Clicked(sheet));
    }

    private static string? Clicked(Worksheet sheet) =>
        ((FormControlObject)sheet.Objects.Single().Content).Properties.MacroFor(FormControlEvent.Clicked);
}
