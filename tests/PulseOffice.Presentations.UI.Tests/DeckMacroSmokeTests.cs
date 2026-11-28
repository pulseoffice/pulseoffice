using PulseOffice.Foundation.Modules;
using PulseOffice.Tests.Shared;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckMacroSmokeTests
{
    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Deck(string language)
    {
        var fixture = new DeckFacadeContractTests.Fixture();
        var smoke = new MacroSmoke(ModuleKind.Presentations, new Dictionary<string, object> { ["deck"] = fixture.Facade }, fixture.History);
        var slides = fixture.Facade.SlideCount;
        smoke.Run(language, new("deck.SetTitle(1, \"Hello\"); deck.SetNotes(1, deck.Title(1)); deck.AddSlide()"));
        Assert.Equal("Hello", fixture.Facade.Notes(1));
        Assert.Equal(slides + 1, fixture.Facade.SlideCount);
        smoke.UndoInOneStep();
        Assert.NotEqual("Hello", fixture.Facade.Title(1));
        Assert.Equal(slides, fixture.Facade.SlideCount);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Deck_masters_tables_and_files(string language)
    {
        var fixture = new DeckFacadeContractTests.Fixture();
        fixture.AddTable();
        var table = fixture.Deck.Slides[1].Elements.Count;
        var layouts = fixture.Deck.Masters[0].Layouts.Count;
        var image = Quoted(fixture.File("logo.png", [0x89, 0x50, 0x4E, 0x47, 1]));
        var data = Quoted(fixture.File("dati.csv", System.Text.Encoding.UTF8.GetBytes("Mese,Nord\nGen,1\nFeb,2\n")));
        var media = Quoted(fixture.File("suono.wav", [1, 2, 3]));
        var smoke = new MacroSmoke(ModuleKind.Presentations, new Dictionary<string, object> { ["deck"] = fixture.Facade }, fixture.History)
        {
            Permissions = fixture.Permissions,
            ReadsFiles = true,
        };
        var lines = new[]
        {
            "copy = deck.DuplicateLayout('', 'TitleOnly', 'Copia')",
            "deck.RenameLayout('', copy, 'Riepilogo')",
            "deck.ApplyLayout(1, '', 'Riepilogo')",
            "deck.SetPlaceholderText('', 'Riepilogo', 'Title', 'Titolo')",
            "deck.SetPlaceholderFormat('', 'Riepilogo', 'Title', TRUE, FALSE, 32, '#112233', 'Center')",
            "deck.SetMasterBackground('', '#FFFFFF')",
            "deck.SetLayoutBackground('', 'Blank', 'Accent2')",
            "deck.RenameMaster('', 'Base')",
            $"deck.InsertTableRows(2, {table}, 2, 1)",
            $"deck.InsertTableColumns(2, {table}, 1, 1)",
            $"deck.MergeTableCells(2, {table}, 2, 1, 2, 2)",
            $"deck.SplitTableCell(2, {table}, 2, 1)",
            $"deck.SetTableCellRuns(2, {table}, 2, 1, '[{{\"text\":\"X\",\"bold\":true}}]')",
            $"deck.SetTableCellFill(2, {table}, 1, 1, 1, 2, '#EEEEEE')",
            $"deck.SetTableCellBorders(2, {table}, 1, 1, 1, 1, '#000000', 1)",
            $"deck.SetTableCellMargins(2, {table}, 1, 1, 1, 1, 2, 2, 2, 2)",
            $"deck.SetTableCellDirection(2, {table}, 1, 1, 1, 1, 'Up')",
            $"deck.SetTableStyle(2, {table}, 'elegant')",
            $"deck.SetTableBanding(2, {table}, TRUE, TRUE, FALSE, FALSE, FALSE, FALSE)",
            $"deck.DeleteTableRows(2, {table}, 2, 1)",
            $"deck.DeleteTableColumns(2, {table}, 1, 1)",
            $"deck.InsertImage(2, {image})",
            $"deck.InsertChart(2, {data}, 'Column')",
            $"deck.InsertMedia(2, {media})",
            "deck.ApplyLayout(1, '', 'TitleSlide')",
            "deck.DeleteLayout('', copy)",
            "deck.DeleteUnusedLayouts()",
            "deck.DeleteUnusedMasters()",
        };
        var javaScript = "var " + string.Join(";\n", lines).Replace("TRUE", "true", StringComparison.Ordinal).Replace("FALSE", "false", StringComparison.Ordinal) + ";";
        var python = string.Join("\n", lines).Replace("TRUE", "True", StringComparison.Ordinal).Replace("FALSE", "False", StringComparison.Ordinal);

        smoke.Run(language, new MacroSource(javaScript, python));

        Assert.Equal(layouts, fixture.Deck.Masters[0].Layouts.Count);
        Assert.Equal("Base", fixture.Deck.Masters[0].Name);
        Assert.Equal(table + 3, fixture.Deck.Slides[1].Elements.Count);
        smoke.UndoInOneStep();
        Assert.NotEqual("Base", fixture.Deck.Masters[0].Name);
        Assert.Equal(table, fixture.Deck.Slides[1].Elements.Count);
    }

    private string Quoted(string path) => System.Text.Json.JsonSerializer.Serialize(path);
}
