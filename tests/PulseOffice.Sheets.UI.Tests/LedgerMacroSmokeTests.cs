using PulseOffice.Foundation.Modules;
using PulseOffice.Tests.Shared;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class LedgerMacroSmokeTests
{
    private sealed class Scene : IDisposable
    {
        public Scene()
        {
            Smoke = new MacroSmoke(ModuleKind.Sheets, new Dictionary<string, object>
            {
                ["doc"] = F.Doc,
                ["sheet"] = F.Sheet,
                ["pivot"] = F.Pivot,
                ["page"] = F.Page,
                ["rules"] = F.Rules,
                ["validation"] = F.Validation,
                ["filter"] = F.Filter,
                ["scenarios"] = F.Scenarios,
                ["book"] = F.Book,
                ["cells"] = F.Cells,
                ["objects"] = F.Objects,
                ["comments"] = F.Comments,
            }, F.History) { Permissions = F.Permissions };
        }

        public LedgerFacadeContractTests.Fixture F { get; } = new();

        public MacroSmoke Smoke { get; }

        public string Read(string reference) => F.Sheet.Read(reference) ?? string.Empty;

        public void Dispose() => F.Dispose();
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Doc(string language)
    {
        using var s = new Scene();
        s.Smoke.Run(language, new("doc.AddSheet(\"Extra\"); doc.DefineName(\"Rate\", \"$B$1\"); sheet.Write(\"A1\", doc.SheetNames[2])"));
        Assert.Contains("Extra", s.F.Doc.SheetNames);
        Assert.Contains("Rate", s.F.Doc.Names);
        Assert.Equal("Extra", s.Read("A1"));
        s.Smoke.UndoInOneStep();
        Assert.DoesNotContain("Extra", s.F.Doc.SheetNames);
        Assert.DoesNotContain("Rate", s.F.Doc.Names);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Sheet(string language)
    {
        using var s = new Scene();
        s.Smoke.Run(language, new("sheet.Write(\"A1\", \"hello\"); sheet.SetFormula(\"B1\", \"=LEN(A1)\"); sheet.Write(\"C1\", sheet.Read(\"A1\") + \"!\")"));
        Assert.Equal("hello!", s.Read("C1"));
        Assert.Equal(5, s.F.Sheet.Number("B1"));
        s.Smoke.UndoInOneStep();
        Assert.True(s.F.Sheet.IsEmpty("A1"));
        Assert.True(s.F.Sheet.IsEmpty("C1"));
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Pivot(string language)
    {
        using var s = new Scene();
        s.F.Table();
        s.Smoke.Run(language, new("pivot.Create(\"Sales\", \"A1:C4\", \"F1\", [\"Region\"], [], [\"Amount\"]); sheet.Write(\"J1\", pivot.Names[0])"));
        Assert.Equal(1, s.F.Pivot.Count);
        Assert.Equal("Sales", s.Read("J1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(0, s.F.Pivot.Count);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Page(string language)
    {
        using var s = new Scene();
        var before = s.F.Page.Orientation;
        s.Smoke.Run(language, new("page.Orientation = \"Landscape\"; page.Margins(15); sheet.Write(\"A1\", page.Orientation)"));
        Assert.Equal("Landscape", s.F.Page.Orientation);
        Assert.Equal("Landscape", s.Read("A1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(before, s.F.Page.Orientation);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Rules(string language)
    {
        using var s = new Scene();
        s.F.Table();
        s.Smoke.Run(language, new("rules.AddCondition(\"C2:C4\", \">\", \"3\", \"#FFEB84\"); sheet.Write(\"E1\", rules.List())"));
        Assert.Equal(1, s.F.Rules.Count);
        Assert.Contains("C2:C4", s.Read("E1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(0, s.F.Rules.Count);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Validation(string language)
    {
        using var s = new Scene();
        s.Smoke.Run(language, new("validation.AddList(\"A1:A3\", [\"a\", \"b\"]); sheet.Write(\"E1\", validation.Count)"));
        Assert.Equal(1, s.F.Validation.Count);
        Assert.Equal(1, s.F.Sheet.Number("E1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(0, s.F.Validation.Count);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Filter(string language)
    {
        using var s = new Scene();
        s.F.Table();
        s.Smoke.Run(language, new("filter.Activate(\"A1:C4\"); filter.ByValues(1, [\"North\"]); sheet.Write(\"E1\", filter.Range)"));
        Assert.True(s.F.Filter.IsActive);
        Assert.Equal(1, s.F.Filter.HiddenRows);
        Assert.Equal(s.F.Filter.Range, s.Read("E1"));
        s.Smoke.UndoInOneStep();
        Assert.False(s.F.Filter.IsActive);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Scenarios(string language)
    {
        using var s = new Scene();
        s.F.Table();
        s.Smoke.Run(language, new("scenarios.Capture(\"Base\", \"C2:C4\"); sheet.Write(\"E1\", scenarios.RangeOf(\"Base\"))"));
        Assert.Equal(1, s.F.Scenarios.Count);
        Assert.Contains("C2", s.Read("E1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(0, s.F.Scenarios.Count);
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Book(string language)
    {
        using var s = new Scene();
        s.F.Table();
        s.Smoke.Run(language, new("book.DefineTable(\"Sales\", \"A1:C4\", true); book.SetTabColor(\"Second\", \"#FF0000\"); sheet.Write(\"E1\", book.Tables())"));
        Assert.Contains("Sales", s.F.Book.Tables());
        Assert.Contains("Sales", s.Read("E1"));
        s.Smoke.UndoInOneStep();
        Assert.DoesNotContain("Sales", s.F.Book.Tables());
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Cells(string language)
    {
        using var s = new Scene();
        s.Smoke.Run(language, new("cells.SetHyperlink(\"A1\", \"https://example.com/\", \"tip\"); sheet.Write(\"B1\", cells.Info(\"A1\"))"));
        Assert.Contains("example.com", s.F.Cells.Info("A1"));
        Assert.Contains("example.com", s.Read("B1"));
        s.Smoke.UndoInOneStep();
        Assert.DoesNotContain("example.com", s.F.Cells.Info("A1"));
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Objects(string language)
    {
        using var s = new Scene();
        var id = s.F.Shape();
        s.Smoke.Run(language, new($"objects.Rename(\"{id}\", \"Boxed\"); objects.SetShapeText(\"{id}\", \"Hi\"); sheet.Write(\"A1\", objects.List())"));
        Assert.Contains("Boxed", s.F.Objects.List());
        Assert.Contains("Boxed", s.Read("A1"));
        s.Smoke.UndoInOneStep();
        Assert.DoesNotContain("Boxed", s.F.Objects.List());
    }

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public void Comments(string language)
    {
        using var s = new Scene();
        s.Smoke.Run(language, new("comments.Add(\"A1\", \"Note\"); sheet.Write(\"B1\", comments.Count)"));
        Assert.Equal(1, s.F.Comments.Count);
        Assert.Equal(1, s.F.Sheet.Number("B1"));
        s.Smoke.UndoInOneStep();
        Assert.Equal(0, s.F.Comments.Count);
    }
}
