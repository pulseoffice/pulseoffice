using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record LabelSides(bool Top, bool Left, bool Bottom, bool Right)
{
    public bool Any => Top || Left || Bottom || Right;
}

public interface INamesFromLabels
{
    LabelSides Guess(Worksheet sheet, CellRange selection);

    IReadOnlyList<DefinedName> Plan(Worksheet sheet, CellRange selection, LabelSides sides);
}

public sealed class NamesFromLabels(IDefinedNameRules rules) : INamesFromLabels
{
    private readonly SheetNameQuoting _quoting = new();

    public LabelSides Guess(Worksheet sheet, CellRange selection)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var left = selection.ColumnCount > 1 && Texts(sheet, Enumerable.Range(selection.Start.Row + 1, Math.Max(0, selection.RowCount - 1)).Select(row => new CellAddress(row, selection.Start.Column)));
        var top = selection.RowCount > 1 && Texts(sheet, Enumerable.Range(selection.Start.Column + (left ? 1 : 0), selection.ColumnCount - (left ? 1 : 0)).Select(column => new CellAddress(selection.Start.Row, column)));
        if (!top && !left) top = selection.RowCount > 1;
        if (!top && !left) left = selection.ColumnCount > 1;
        return new LabelSides(top, left, false, false);
    }

    public IReadOnlyList<DefinedName> Plan(Worksheet sheet, CellRange selection, LabelSides sides)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(sides);
        var top = selection.Start.Row + (sides.Top ? 1 : 0);
        var bottom = selection.End.Row - (sides.Bottom ? 1 : 0);
        var first = selection.Start.Column + (sides.Left ? 1 : 0);
        var last = selection.End.Column - (sides.Right ? 1 : 0);
        if (top > bottom || first > last) return [];

        var planned = new List<DefinedName>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(CellAddress label, CellRange range)
        {
            var name = rules.Sanitised(sheet[label].Value.ToString());
            if (name.Length == 0 || !rules.IsValid(name) || !taken.Add(name)) return;
            planned.Add(new DefinedName(name, _quoting.Qualified(sheet.Name, Absolute(range))));
        }

        for (var column = first; column <= last; column++)
        {
            if (sides.Top) Add(new CellAddress(selection.Start.Row, column), new CellRange(new CellAddress(top, column), new CellAddress(bottom, column)));
            if (sides.Bottom) Add(new CellAddress(selection.End.Row, column), new CellRange(new CellAddress(top, column), new CellAddress(bottom, column)));
        }
        for (var row = top; row <= bottom; row++)
        {
            if (sides.Left) Add(new CellAddress(row, selection.Start.Column), new CellRange(new CellAddress(row, first), new CellAddress(row, last)));
            if (sides.Right) Add(new CellAddress(row, selection.End.Column), new CellRange(new CellAddress(row, first), new CellAddress(row, last)));
        }
        return planned;
    }

    private bool Texts(Worksheet sheet, IEnumerable<CellAddress> cells)
    {
        var list = cells.ToList();
        return list.Count > 0 && list.All(cell => sheet[cell].Value.Kind == ValueKind.Text && sheet[cell].Value.ToString().Length > 0);
    }

    private string Absolute(CellRange range) => range.IsSingleCell
        ? range.Start.ToA1(true, true)
        : $"{range.Start.ToA1(true, true)}:{range.End.ToA1(true, true)}";
}
