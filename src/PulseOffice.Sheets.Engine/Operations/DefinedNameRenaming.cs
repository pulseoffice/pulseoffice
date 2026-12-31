using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Engine.Recalculation;

namespace PulseOffice.Sheets.Engine.Operations;

public interface IDefinedNameRenaming
{
    void Replace(CalculationEngine engine, DefinedName? before, DefinedName? after);
}

public sealed class DefinedNameRenaming : IDefinedNameRenaming
{
    public void Replace(CalculationEngine engine, DefinedName? before, DefinedName? after)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var workbook = engine.Workbook;
        var renamed = before is not null && after is not null && !string.Equals(before.Name, after.Name, StringComparison.OrdinalIgnoreCase);
        engine.Batch(() =>
        {
            if (renamed) Rewrite(workbook, before!, after!.Name);
            if (before is not null) workbook.RemoveName(before.Name, before.Scope);
            if (after is not null) workbook.DefineName(after);
        });
        engine.RecalculateAll();
    }

    private static void Rewrite(Workbook workbook, DefinedName before, string newName)
    {
        foreach (var sheet in workbook.Sheets)
        {
            if (!Sees(workbook, sheet.Name, before)) continue;
            foreach (var (address, cell) in sheet.NonEmptyCells().Where(pair => Mentions(pair.Value.Formula, before.Name)).ToList())
                if (Renamed(cell.Formula!, before.Name, newName) is { } rewritten)
                    sheet[address] = cell with { Formula = rewritten };
        }

        foreach (var other in workbook.DefinedNames.Where(name => name != before && Mentions(name.Expression, before.Name)).ToList())
        {
            if (other.Scope is { } scope ? !Sees(workbook, scope, before) : before.Scope is not null) continue;
            if (Renamed(other.Expression, before.Name, newName) is not { } rewritten) continue;
            workbook.RemoveName(other.Name, other.Scope);
            workbook.DefineName(other with { Expression = rewritten });
        }
    }

    private static bool Sees(Workbook workbook, string sheetName, DefinedName name) =>
        name.Scope is { } scope
            ? string.Equals(scope, sheetName, StringComparison.OrdinalIgnoreCase)
            : workbook.FindName(name.Name, sheetName) is not { Scope: not null };

    private static bool Mentions(string? formula, string name) =>
        formula is not null && formula.Contains(name, StringComparison.OrdinalIgnoreCase);

    private static string? Renamed(string formula, string name, string newName)
    {
        var renamer = new NameRenamer(name, newName);
        var prefixed = formula.StartsWith('=') ? formula : "=" + formula;
        if (renamer.Rewrite(prefixed) is not { } rewritten || !renamer.Changed) return null;
        return formula.StartsWith('=') ? rewritten : rewritten[1..];
    }

    private sealed class NameRenamer(string name, string newName) : FormulaRewriter
    {
        public bool Changed { get; private set; }

        public override FormulaNode VisitReference(ReferenceNode node) => node;

        public override FormulaNode VisitRange(RangeNode node) => node;

        public override FormulaNode VisitName(NameNode node)
        {
            if (node.SheetName is not null || !string.Equals(node.Name, name, StringComparison.OrdinalIgnoreCase)) return node;
            Changed = true;
            return node with { Name = newName };
        }
    }
}
