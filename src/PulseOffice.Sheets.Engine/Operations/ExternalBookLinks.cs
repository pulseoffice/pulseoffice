using System.Text.RegularExpressions;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record ExternalBookUse(string Target, IReadOnlyList<string> Sheets, int Formulas);

public interface IExternalBookLinks
{
    IReadOnlyList<ExternalBookUse> Uses(Workbook workbook);

    void Register(Workbook workbook);

    void Update(Workbook workbook, string target, Workbook source);

    int Break(Workbook workbook, string target);

    int ChangeSource(Workbook workbook, string target, string replacement);
}

public sealed class ExternalBookLinks : IExternalBookLinks
{
    private static readonly Regex Reference = new(
        @"'\[(?<book>(?:[^\]']|'')+)\](?<sheet>(?:[^']|'')+)'[.!]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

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
                sheet[address] = cell with
                {
                    Formula = Reference.Replace(cell.Formula!, match => Unquoted(match.Groups["book"].Value) == target
                        ? $"'[{replacement.Replace("'", "''", StringComparison.Ordinal)}]{match.Groups["sheet"].Value}'{match.Value[^1]}"
                        : match.Value),
                };
                count++;
            }
        if (workbook.ExternalBooks.Find(target) is { } book) book.Target = replacement;
        return count;
    }

    private bool Refers(string? formula, string target) =>
        formula is not null && References(formula).Any(pair => pair.Book == target);

    private IEnumerable<(string Book, string Sheet)> References(string formula) =>
        formula.Contains("'[", StringComparison.Ordinal)
            ? Reference.Matches(formula).Select(match => (Unquoted(match.Groups["book"].Value), Unquoted(match.Groups["sheet"].Value)))
            : [];

    private IEnumerable<string> Formulas(Workbook workbook) =>
        workbook.Sheets.SelectMany(sheet => sheet.NonEmptyCells()).Select(pair => pair.Value.Formula).OfType<string>();

    private string Unquoted(string text) => text.Replace("''", "'", StringComparison.Ordinal);
}
