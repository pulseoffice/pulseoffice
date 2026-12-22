using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Sheets.UI;

public interface IPivotStarterLayout
{
    void Seed(PivotLayoutModel model, Func<int, bool> numeric, Func<int, bool>? date = null);
}

public sealed class PivotStarterLayout : IPivotStarterLayout
{
    public void Seed(PivotLayoutModel model, Func<int, bool> numeric, Func<int, bool>? date = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(numeric);
        var columns = Enumerable.Range(0, model.Columns.Count).ToList();
        if (columns.Count == 0) return;
        var label = columns.FirstOrDefault(column => !numeric(column) && date?.Invoke(column) != true, -1);
        if (label < 0) label = columns.FirstOrDefault(column => !numeric(column), -1);
        var value = columns.FirstOrDefault(column => numeric(column) && column != label && !Identifier(model.Columns[column]), -1);
        if (label >= 0) model.Place(label, PivotArea.Row);
        if (value >= 0)
        {
            model.Place(value, PivotArea.Value);
            return;
        }

        var counted = label >= 0 ? label : columns[0];
        if (label >= 0 && columns.FirstOrDefault(column => column != label && !Identifier(model.Columns[column]), -1) is var other and >= 0) counted = other;
        model.Place(counted, PivotArea.Value);
        model.Aggregate(counted, PivotAggregation.Count);
    }

    private static readonly HashSet<string> IdentifierNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id", "#", "n", "n.", "no", "no.", "nr", "nr.", "num", "number", "key", "code", "codice", "index", "row",
    };

    private static bool Identifier(string header)
    {
        var name = header.Trim();
        return IdentifierNames.Contains(name)
            || name.EndsWith("_id", StringComparison.OrdinalIgnoreCase)
            || name.EndsWith(" id", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("id_", StringComparison.OrdinalIgnoreCase);
    }
}
