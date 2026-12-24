using PulseOffice.Sheets.Engine.Parsing;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record ExternalBookUse(string Target, IReadOnlyList<string> Sheets, int Formulas);

public interface IExternalBookLinks
{
    IReadOnlyList<ExternalBookUse> Uses(Workbook workbook);

    void Register(Workbook workbook);

    void Update(Workbook workbook, string target, Workbook source);

    int Break(Workbook workbook, string target);

    int ChangeSource(Workbook workbook, string target, string replacement);

    int Localize(Workbook workbook, string documentFolder, StringComparison pathComparison);

    bool AwaitsSource(Workbook workbook, string formula);
}

public sealed class ExternalBookLinks : IExternalBookLinks
{
    public IReadOnlyList<ExternalBookUse> Uses(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var found = new Dictionary<string, (HashSet<string> Sheets, int Count)>(StringComparer.Ordinal);
        foreach (var book in workbook.ExternalBooks.All) found[book.Target] = ([.. book.Sheets.Select(sheet => sheet.Name)], 0);
        foreach (var formula in Formulas(workbook))
            foreach (var target in References(formula).GroupBy(pair => pair.Book))
            {
                var entry = found.TryGetValue(target.Key, out var known) ? known : ([], 0);
                foreach (var (_, sheet) in target) entry.Sheets.Add(sheet);
                found[target.Key] = (entry.Sheets, entry.Count + 1);
            }
        return [.. found.Select(pair => new ExternalBookUse(pair.Key, [.. pair.Value.Sheets], pair.Value.Count))];
    }

    public void Register(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        foreach (var use in Uses(workbook))
        {
            var book = workbook.ExternalBooks.Book(use.Target);
            foreach (var sheet in use.Sheets) book.Sheet(sheet);
        }
    }

    public void Update(Workbook workbook, string target, Workbook source)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(source);
        var book = workbook.ExternalBooks.Book(target);
        var wanted = Uses(workbook).FirstOrDefault(use => use.Target == target)?.Sheets ?? [];
        foreach (var name in wanted.Concat(book.Sheets.Select(sheet => sheet.Name)).Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        {
            var cached = book.Sheet(name);
            cached.Cells.Clear();
            if (source.FindSheet(name) is not { } sheet) continue;
            foreach (var (address, cell) in sheet.NonEmptyCells())
                if (!cell.Value.IsEmpty) cached.Cells[address] = cell.Value;
        }
    }

    public int Break(Workbook workbook, string target)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var count = 0;
        foreach (var sheet in workbook.Sheets)
            foreach (var (address, cell) in sheet.NonEmptyCells().Where(pair => Refers(pair.Value.Formula, target)).ToList())
            {
                sheet[address] = cell with { Formula = null };
                count++;
            }
        if (workbook.ExternalBooks.Find(target) is { } book) workbook.ExternalBooks.Remove(book);
        return count;
    }

    public int ChangeSource(Workbook workbook, string target, string replacement)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentException.ThrowIfNullOrWhiteSpace(replacement);
        var count = 0;
        foreach (var sheet in workbook.Sheets)
            foreach (var (address, cell) in sheet.NonEmptyCells().Where(pair => Refers(pair.Value.Formula, target)).ToList())
            {
                var retarget = new ExternalBookRetarget(target, replacement);
                if (retarget.Rewrite(cell.Formula!) is { } rewritten) sheet[address] = cell with { Formula = rewritten };
                count++;
            }
        if (workbook.ExternalBooks.Find(target) is { } book)
        {
            if (workbook.ExternalBooks.Find(replacement) is null) book.Target = replacement;
            else workbook.ExternalBooks.Remove(book);
        }
        return count;
    }

    public int Localize(Workbook workbook, string documentFolder, StringComparison pathComparison)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentFolder);
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(documentFolder));
        var count = 0;
        foreach (var use in Uses(workbook).Where(use => Path.IsPathRooted(use.Target)))
        {
            var full = Path.GetFullPath(use.Target);
            if (!string.Equals(Path.GetDirectoryName(full), folder, pathComparison)) continue;
            count += ChangeSource(workbook, use.Target, Path.GetFileName(full));
        }
        return count;
    }

    public bool AwaitsSource(Workbook workbook, string formula)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(formula);
        return References(formula).Any(pair => workbook.ExternalBooks.Find(pair.Book)?.Find(pair.Sheet) is not { Cells.Count: > 0 });
    }

    private bool Refers(string? formula, string target) =>
        formula is not null && References(formula).Any(pair => pair.Book == target);

    private IEnumerable<(string Book, string Sheet)> References(string formula)
    {
        if (!formula.Contains('[', StringComparison.Ordinal)) return [];
        var collector = new ExternalBookCollector();
        return collector.Rewrite(formula) is null ? [] : collector.Found;
    }

    private IEnumerable<string> Formulas(Workbook workbook) =>
        workbook.Sheets.SelectMany(sheet => sheet.NonEmptyCells()).Select(pair => pair.Value.Formula).OfType<string>();
}

internal sealed class ExternalSheetName
{
    public (string Book, string Sheet)? Split(string? sheetName)
    {
        if (sheetName is not { Length: > 2 } || sheetName[0] != '[') return null;
        var close = sheetName.IndexOf(']', StringComparison.Ordinal);
        return close < 2 ? null : (sheetName[1..close], sheetName[(close + 1)..]);
    }
}

internal sealed class ExternalBookCollector : FormulaRewriter
{
    private readonly ExternalSheetName _names = new();

    public List<(string Book, string Sheet)> Found { get; } = [];

    public override FormulaNode VisitReference(ReferenceNode node) => Seen(node, node.SheetName);

    public override FormulaNode VisitRange(RangeNode node) => Seen(node, node.SheetName);

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) => Seen(node, node.SheetName);

    private FormulaNode Seen(FormulaNode node, string? sheetName)
    {
        if (_names.Split(sheetName) is { } external) Found.Add(external);
        return node;
    }
}

internal sealed class ExternalBookRetarget(string target, string replacement) : FormulaRewriter
{
    private readonly ExternalSheetName _names = new();

    public override FormulaNode VisitReference(ReferenceNode node) => node with { SheetName = Retargeted(node.SheetName) };

    public override FormulaNode VisitRange(RangeNode node) => node with { SheetName = Retargeted(node.SheetName), LastSheetName = Retargeted(node.LastSheetName) };

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) => node with { SheetName = Retargeted(node.SheetName) };

    private string? Retargeted(string? sheetName) =>
        _names.Split(sheetName) is { } external && external.Book == target ? $"[{replacement}]{external.Sheet}" : sheetName;
}
