using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;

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
            foreach (var target in References(formula).GroupBy(reference => reference.Book))
            {
                var entry = found.TryGetValue(target.Key, out var known) ? known : ([], 0);
                foreach (var sheet in target.Select(reference => reference.Sheet).Where(sheet => sheet.Length > 0)) entry.Sheets.Add(sheet);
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
        var used = Uses(workbook).FirstOrDefault(use => use.Target == target)?.Sheets ?? [];
        var wanted = used.Concat(book.Sheets.Select(sheet => sheet.Name)).Concat(ReadNames(workbook, book, source));
        foreach (var name in wanted.Distinct(StringComparer.OrdinalIgnoreCase).ToList())
        {
            var cached = book.Sheet(name);
            cached.Cells.Clear();
            if (source.FindSheet(name) is not { } sheet) continue;
            foreach (var (address, cell) in sheet.NonEmptyCells())
                if (!cell.Value.IsEmpty) cached.Cells[address] = cell.Value;
        }
    }

    private List<string> ReadNames(Workbook workbook, ExternalWorkbook book, Workbook source)
    {
        var waiting = new Queue<(string Sheet, string Name)>(Formulas(workbook).SelectMany(References)
            .Where(reference => reference.Book == book.Target && reference.Name is not null).Select(reference => (reference.Sheet, reference.Name!)));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sheets = new List<string>();
        book.Names.Clear();
        while (waiting.TryDequeue(out var next))
        {
            var key = book.NameKey(next.Sheet, next.Name);
            if (!seen.Add(key) || Expression(source, next.Sheet, next.Name) is not { } expression) continue;
            book.Names[key] = expression;
            var collector = new ExternalBookCollector(book.Target, next.Sheet);
            if (collector.Rewrite("=" + expression.TrimStart('=')) is null) continue;
            foreach (var inner in collector.Found.Where(reference => reference.Book == book.Target))
                if (inner.Name is { } name) waiting.Enqueue((inner.Sheet, name));
                else if (inner.Sheet.Length > 0) sheets.Add(inner.Sheet);
        }
        return sheets;
    }

    private string? Expression(Workbook source, string sheet, string name)
    {
        if (source.ResolveName(name, sheet.Length > 0 ? sheet : null) is { } defined) return defined.Expression;
        if (source.DatabaseRanges.Find(name) is not { } table || table.SheetIndex < 0 || table.SheetIndex >= source.Sheets.Count) return null;
        var range = table.RangeWithoutTotals;
        if (table.HasHeader && range.RowCount > 1) range = new CellRange(new CellAddress(range.Start.Row + 1, range.Start.Column), range.End);
        return $"{_quoting.QualifiedInFile(source.Sheets[table.SheetIndex].Name, range.Start.ToA1(true, true))}:{range.End.ToA1(true, true)}";
    }

    private readonly SheetNameQuoting _quoting = new();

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
        count += RewriteNames(workbook, target, () => new ExternalBookFreezer(workbook.ExternalBooks, target));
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
        count += RewriteNames(workbook, target, () => new ExternalBookRetarget(target, replacement));
        if (workbook.ExternalBooks.Find(target) is { } book)
        {
            if (workbook.ExternalBooks.Find(replacement) is null) book.Target = replacement;
            else workbook.ExternalBooks.Remove(book);
        }
        return count;
    }

    private int RewriteNames(Workbook workbook, string target, Func<FormulaRewriter> rewriter)
    {
        var names = workbook.DefinedNames.Where(name => Refers("=" + name.Expression.TrimStart('='), target)).ToList();
        foreach (var name in names)
            if (rewriter().Rewrite("=" + name.Expression.TrimStart('=')) is { } rewritten) workbook.DefineName(name with { Expression = rewritten[1..] });
        return names.Count;
    }

    public int Localize(Workbook workbook, string documentFolder, StringComparison pathComparison)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentFolder);
        var count = 0;
        foreach (var use in Uses(workbook))
            if (_paths.Localized(use.Target, documentFolder, pathComparison) is { } local && local != use.Target)
                count += ChangeSource(workbook, use.Target, local);
        return count;
    }

    private readonly ExternalBookPaths _paths = new();

    public bool AwaitsSource(Workbook workbook, string formula)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(formula);
        return References(formula).Any(reference => workbook.ExternalBooks.Find(reference.Book) is not { } book
            || (reference.Name is { } name ? book.FindName(reference.Sheet, name) is null : book.Find(reference.Sheet) is not { Cells.Count: > 0 }));
    }

    private bool Refers(string? formula, string target) =>
        formula is not null && References(formula).Any(reference => reference.Book == target);

    private IEnumerable<ExternalReferenceUse> References(string formula)
    {
        if (formula.AsSpan().IndexOfAny('[', '!') < 0) return [];
        var collector = new ExternalBookCollector();
        return collector.Rewrite(formula) is null ? [] : collector.Found;
    }

    private IEnumerable<string> Formulas(Workbook workbook) =>
        workbook.Sheets.SelectMany(sheet => sheet.NonEmptyCells()).Select(pair => pair.Value.Formula).OfType<string>()
            .Concat(workbook.DefinedNames.Select(name => "=" + name.Expression.TrimStart('=')));
}

public sealed class ExternalBookPaths
{
    public string? Localized(string target, string documentFolder, StringComparison comparison)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentFolder);
        if (Rooted(target) is not { } full) return null;
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(documentFolder)) + Path.DirectorySeparatorChar;
        return full.StartsWith(folder, comparison) ? full[folder.Length..].Replace(Path.DirectorySeparatorChar, '/') : null;
    }

    public string PathOf(string target, string? documentFolder, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(exists);
        if (Rooted(target) is not { } full)
            return Path.GetFullPath(documentFolder is { Length: > 0 } ? Path.Combine(documentFolder, target) : target);
        if (documentFolder is not { Length: > 0 } || exists(full)) return full;
        var parts = full.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        for (var kept = 1; kept <= Math.Min(parts.Length, MostFoldersMoved); kept++)
            if (Path.GetFullPath(Path.Combine([documentFolder, .. parts[^kept..]])) is var moved && exists(moved)) return moved;
        return full;
    }

    private const int MostFoldersMoved = 4;

    private string? Rooted(string target)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.IsFile && target.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) return Path.GetFullPath(uri.LocalPath);
        return Path.IsPathRooted(target) ? Path.GetFullPath(target) : null;
    }
}

internal sealed record ExternalReferenceUse(string Book, string Sheet, string? Name = null);

internal sealed class ExternalSheetName
{
    public (string Book, string Sheet)? Split(string? sheetName)
    {
        if (sheetName is not { Length: > 2 } || sheetName[0] != '[') return null;
        var close = sheetName.IndexOf(']', StringComparison.Ordinal);
        return close < 2 ? null : (sheetName[1..close], sheetName[(close + 1)..]);
    }
}

internal sealed class ExternalBookCollector(string? ownBook = null, string? ownSheet = null) : FormulaRewriter
{
    private readonly ExternalSheetName _names = new();

    public List<ExternalReferenceUse> Found { get; } = [];

    public override FormulaNode VisitReference(ReferenceNode node) => Seen(node, node.SheetName, null);

    public override FormulaNode VisitRange(RangeNode node) => Seen(node, node.SheetName, null);

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) => Seen(node, node.SheetName, null);

    public override FormulaNode VisitName(NameNode node) => Seen(node, node.SheetName, node.Name);

    private FormulaNode Seen(FormulaNode node, string? sheetName, string? name)
    {
        if (_names.Split(sheetName) is { } external) Found.Add(new ExternalReferenceUse(external.Book, external.Sheet, name));
        else if (ownBook is not null) Found.Add(new ExternalReferenceUse(ownBook, sheetName ?? ownSheet ?? string.Empty, name));
        return node;
    }
}

internal sealed class ExternalBookRetarget(string target, string replacement) : FormulaRewriter
{
    private readonly ExternalSheetName _names = new();

    public override FormulaNode VisitReference(ReferenceNode node) => node with { SheetName = Retargeted(node.SheetName) };

    public override FormulaNode VisitRange(RangeNode node) => node with { SheetName = Retargeted(node.SheetName), LastSheetName = Retargeted(node.LastSheetName) };

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) => node with { SheetName = Retargeted(node.SheetName) };

    public override FormulaNode VisitName(NameNode node) => node with { SheetName = Retargeted(node.SheetName) };

    private string? Retargeted(string? sheetName) =>
        _names.Split(sheetName) is { } external && external.Book == target ? $"[{replacement}]{external.Sheet}" : sheetName;
}

internal sealed class ExternalBookFreezer(ExternalWorkbookCollection books, string target) : FormulaRewriter
{
    private const int MostCells = 4096;

    private readonly ExternalSheetName _names = new();

    public override FormulaNode VisitReference(ReferenceNode node) =>
        Own(node.SheetName) is { } sheet ? Value(sheet, node.Address) : node;

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) =>
        Own(node.SheetName) is { } sheet ? Value(sheet, node.Anchor) : node;

    public override FormulaNode VisitRange(RangeNode node)
    {
        if (Own(node.SheetName) is not { } name) return node;
        if (books.Find(target)?.Find(name) is not { Cells.Count: > 0 } sheet) return Broken();
        var last = new CellAddress(Math.Min(node.Range.End.Row, sheet.Cells.Keys.Max(cell => cell.Row)), Math.Min(node.Range.End.Column, sheet.Cells.Keys.Max(cell => cell.Column)));
        if (last.Row < node.Range.Start.Row || last.Column < node.Range.Start.Column) return new LiteralNode(CellValue.Number(0));
        var kept = new CellRange(node.Range.Start, last);
        if (kept.CellCount > MostCells) return Broken();
        return new ArrayNode([.. Enumerable.Range(kept.Start.Row, kept.RowCount).Select(row => (IReadOnlyList<FormulaNode>)
            [.. Enumerable.Range(kept.Start.Column, kept.ColumnCount).Select(column => Value(name, new CellAddress(row, column)))])]);
    }

    public override FormulaNode VisitName(NameNode node)
    {
        if (Own(node.SheetName) is not { } sheet) return node;
        if (books.Find(target)?.FindName(sheet, node.Name) is not { } expression) return Broken();
        try
        {
            return new FormulaParser().Parse(expression).Accept(new ExternalNameQualifier(node.SheetName!)) is { } qualified and not NameNode ? qualified.Accept(this) : Broken();
        }
        catch (FormulaSyntaxException)
        {
            return Broken();
        }
    }

    private string? Own(string? sheetName) => _names.Split(sheetName) is { } external && external.Book == target ? external.Sheet : null;

    private FormulaNode Value(string sheet, CellAddress address) =>
        new LiteralNode(books.Find(target)?.Find(sheet)?.ValueAt(address) is { IsEmpty: false } value ? value : CellValue.Number(0));
}

internal sealed class ExternalNameQualifier(string owner) : FormulaRewriter
{
    private readonly ExternalSheetName _names = new();

    public override FormulaNode VisitReference(ReferenceNode node) =>
        Qualified(node.SheetName) is { } sheet ? node with { SheetName = sheet } : Broken();

    public override FormulaNode VisitRange(RangeNode node) =>
        Qualified(node.SheetName) is { } sheet ? node with { SheetName = sheet, LastSheetName = node.LastSheetName is null ? null : Qualified(node.LastSheetName) } : Broken();

    public override FormulaNode VisitSpillReference(SpillReferenceNode node) =>
        Qualified(node.SheetName) is { } sheet ? node with { SheetName = sheet } : Broken();

    public override FormulaNode VisitName(NameNode node) => node.SheetName is null ? node with { SheetName = owner } : node;

    public override FormulaNode VisitTableReference(TableReferenceNode node) => Broken();

    private string? Qualified(string? sheetName)
    {
        if (_names.Split(sheetName) is not null) return sheetName;
        if (_names.Split(owner) is not { } external) return null;
        var sheet = sheetName ?? external.Sheet;
        return sheet.Length == 0 ? null : $"[{external.Book}]{sheet}";
    }
}
