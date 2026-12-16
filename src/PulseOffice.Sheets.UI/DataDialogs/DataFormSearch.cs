using System.Globalization;

namespace PulseOffice.Sheets.UI.DataDialogs;

public interface IDataFormMatcher
{
    bool Matches(IReadOnlyList<string> record, string query, IReadOnlyList<string> criteria);
}

public sealed class DataFormMatcher(CultureInfo culture) : IDataFormMatcher
{
    private static readonly string[] Operators = ["<>", ">=", "<=", "=", ">", "<"];

    public bool Matches(IReadOnlyList<string> record, string query, IReadOnlyList<string> criteria)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(criteria);
        var text = query?.Trim() ?? string.Empty;
        if (text.Length > 0 && !record.Any(value => value.Contains(text, StringComparison.CurrentCultureIgnoreCase))) return false;
        for (var field = 0; field < criteria.Count && field < record.Count; field++)
            if (!Meets(record[field], criteria[field]?.Trim() ?? string.Empty)) return false;
        return true;
    }

    private bool Meets(string value, string criterion)
    {
        if (criterion.Length == 0) return true;
        var op = Operators.FirstOrDefault(candidate => criterion.StartsWith(candidate, StringComparison.Ordinal));
        if (op is null) return value.Contains(criterion, StringComparison.CurrentCultureIgnoreCase);
        var operand = criterion[op.Length..].Trim();
        var order = double.TryParse(value, NumberStyles.Float, culture, out var number) && double.TryParse(operand, NumberStyles.Float, culture, out var limit)
            ? number.CompareTo(limit)
            : string.Compare(value, operand, culture, CompareOptions.IgnoreCase);
        return op switch
        {
            "<>" => order != 0,
            ">=" => order >= 0,
            "<=" => order <= 0,
            "=" => order == 0,
            ">" => order > 0,
            _ => order < 0,
        };
    }
}
