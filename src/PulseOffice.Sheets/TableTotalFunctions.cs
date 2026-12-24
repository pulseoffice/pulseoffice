using System.Globalization;
using System.Text.RegularExpressions;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public sealed record TableTotal(int ColumnOffset, int? Subtotal = null, string? Formula = null, string? Label = null);

public interface ITableTotalFunctions
{
    IReadOnlyList<int> BuiltIn { get; }

    int? SubtotalOf(string formula, DatabaseRange table, int columnOffset, string columnName);

    string FormulaFor(int subtotal, string tableName, string columnName);
}

public sealed partial class TableTotalFunctions : ITableTotalFunctions
{
    public IReadOnlyList<int> BuiltIn { get; } = [101, 102, 103, 104, 105, 107, 109, 110];

    public int? SubtotalOf(string formula, DatabaseRange table, int columnOffset, string columnName)
    {
        ArgumentNullException.ThrowIfNull(formula);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(columnName);
        if (Subtotal().Match(formula) is not { Success: true } match) return null;
        var code = int.Parse(match.Groups["code"].Value, CultureInfo.InvariantCulture);
        if (!BuiltIn.Contains(code)) return null;
        return Names(match.Groups["reference"].Value, table, columnOffset, columnName) ? code : null;
    }

    public string FormulaFor(int subtotal, string tableName, string columnName)
    {
        ArgumentNullException.ThrowIfNull(tableName);
        ArgumentNullException.ThrowIfNull(columnName);
        return $"=SUBTOTAL({subtotal.ToString(CultureInfo.InvariantCulture)};{tableName}[{Escaped(columnName)}])";
    }

    private bool Names(string reference, DatabaseRange table, int columnOffset, string columnName)
    {
        if (Structured().Match(reference) is { Success: true } structured)
        {
            var name = structured.Groups["table"].Value;
            return (name.Length == 0 || string.Equals(name, table.Name, StringComparison.OrdinalIgnoreCase))
                && string.Equals(Unescaped(structured.Groups["column"].Value), columnName, StringComparison.OrdinalIgnoreCase);
        }
        var bang = Math.Max(reference.LastIndexOf('.'), reference.LastIndexOf('!'));
        var area = reference[(bang + 1)..].Replace("$", string.Empty, StringComparison.Ordinal);
        if (!CellRange.TryParseA1(area, out var range)) return false;
        var column = table.Range.Start.Column + columnOffset;
        return range.Start.Column == column && range.End.Column == column && range.Start.Row == table.FirstBodyRow && range.End.Row == table.LastBodyRow;
    }

    private string Escaped(string name) => EscapedCharacter().Replace(name, "'$0");

    private string Unescaped(string name) => UnescapedCharacter().Replace(name, "$1");

    [GeneratedRegex(@"^\s*=?\s*SUBTOTAL\s*\(\s*(?<code>\d{3})\s*[;,]\s*(?<reference>[^;()]+?)\s*\)\s*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Subtotal();

    [GeneratedRegex(@"^(?<table>[\p{L}_\\][\p{L}\p{Nd}_.\\]*)?\[(?:\[#Data\][,;]\s*)?\[?(?<column>(?:[^\[\]']|'.)+)\]?\]$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex Structured();

    [GeneratedRegex(@"[\[\]#']", RegexOptions.CultureInvariant)]
    private static partial Regex EscapedCharacter();

    [GeneratedRegex(@"'(.)", RegexOptions.CultureInvariant)]
    private static partial Regex UnescapedCharacter();
}
