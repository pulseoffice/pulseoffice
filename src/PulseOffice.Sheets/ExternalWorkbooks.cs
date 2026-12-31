using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets;

public sealed record ExternalSheetReference(string Book, string Sheet)
{
    public string SheetName => $"[{Book}]{Sheet}";

    public string FileName => Book.Replace('\\', '/').Split('/').LastOrDefault(part => part.Length > 0) ?? Book;

    public static ExternalSheetReference? Parse(string? sheetName)
    {
        if (sheetName is not { Length: > 2 } || sheetName[0] != '[') return null;
        var close = sheetName.LastIndexOf(']');
        if (close < 2) return null;
        return new ExternalSheetReference(sheetName[1..close], sheetName[(close + 1)..]);
    }
}

public sealed class ExternalSheet(string name)
{
    public string Name { get; } = name;

    public Dictionary<CellAddress, CellValue> Cells { get; } = [];

    public CellValue ValueAt(CellAddress address) => Cells.TryGetValue(address, out var value) ? value : CellValue.Empty;
}

public sealed class ExternalWorkbook(string target)
{
    public string Target { get; set; } = target;

    public List<ExternalSheet> Sheets { get; } = [];

    public Dictionary<string, string> Names { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string NameKey(string? sheet, string name) => string.IsNullOrEmpty(sheet) ? name : $"{sheet}!{name}";

    public string? FindName(string? sheet, string name) =>
        Names.TryGetValue(NameKey(sheet, name), out var own) || Names.TryGetValue(name, out own) ? own : null;

    public ExternalSheet? Find(string sheet) =>
        Sheets.FirstOrDefault(candidate => string.Equals(candidate.Name, sheet, StringComparison.OrdinalIgnoreCase));

    public ExternalSheet Sheet(string sheet)
    {
        if (Find(sheet) is { } found) return found;
        var created = new ExternalSheet(sheet);
        Sheets.Add(created);
        return created;
    }
}

public enum WorkbookLinkUpdates
{
    Ask,
    Never,
    Always,
}

public sealed class ExternalWorkbookCollection
{
    public WorkbookLinkUpdates Updates { get; set; }

    private readonly List<ExternalWorkbook> _books = [];

    public IReadOnlyList<ExternalWorkbook> All => _books;

    public int Count => _books.Count;

    public ExternalWorkbook? Find(string target) =>
        _books.FirstOrDefault(book => string.Equals(book.Target, target, StringComparison.Ordinal));

    public ExternalWorkbook Book(string target)
    {
        if (Find(target) is { } found) return found;
        var created = new ExternalWorkbook(target);
        _books.Add(created);
        return created;
    }

    public bool Remove(ExternalWorkbook book) => _books.Remove(book);

    public ExternalWorkbookMemento Save() => new([.. _books.Select(book =>
        (book.Target, (IReadOnlyList<(string, IReadOnlyDictionary<CellAddress, CellValue>)>)[.. book.Sheets.Select(sheet =>
            (sheet.Name, (IReadOnlyDictionary<CellAddress, CellValue>)new Dictionary<CellAddress, CellValue>(sheet.Cells)))]))], Updates)
    {
        Names = _books.ToDictionary(book => book.Target, book => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(book.Names)),
    };

    public void Restore(ExternalWorkbookMemento memento)
    {
        ArgumentNullException.ThrowIfNull(memento);
        _books.Clear();
        Updates = memento.Updates;
        foreach (var (target, sheets) in memento.Books)
        {
            var book = Book(target);
            foreach (var (name, cells) in sheets)
                foreach (var (address, value) in cells) book.Sheet(name).Cells[address] = value;
            foreach (var (name, _) in sheets) book.Sheet(name);
            foreach (var (name, expression) in memento.Names.GetValueOrDefault(target) ?? new Dictionary<string, string>()) book.Names[name] = expression;
        }
    }

    public void Clear() => _books.Clear();

    public CellValue? ValueAt(ExternalSheetReference reference, CellAddress address) =>
        Find(reference.Book) is { } book ? book.Find(reference.Sheet)?.ValueAt(address) ?? CellValue.Empty : null;
}

public sealed record ExternalWorkbookMemento(
    IReadOnlyList<(string Target, IReadOnlyList<(string Name, IReadOnlyDictionary<CellAddress, CellValue> Cells)> Sheets)> Books,
    WorkbookLinkUpdates Updates = WorkbookLinkUpdates.Ask)
{
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Names { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, string>>();
}
