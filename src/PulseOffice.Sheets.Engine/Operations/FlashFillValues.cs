namespace PulseOffice.Sheets.Engine.Operations;

public sealed record FlashFillNumber(double Value, DateTime? Date);

public sealed record FlashFillValueRow(IReadOnlyList<FlashFillNumber?> Sources, double? Example);

public interface IFlashFillValues
{
    IReadOnlyList<double?>? Infer(IReadOnlyList<FlashFillValueRow> rows, bool exampleIsDate);
}

public sealed class FlashFillValues : IFlashFillValues
{
    private enum Part
    {
        Value,
        Year,
        Month,
        Day,
    }

    public IReadOnlyList<double?>? Infer(IReadOnlyList<FlashFillValueRow> rows, bool exampleIsDate)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var examples = rows.Where(row => row.Example is not null).ToList();
        if (examples.Count == 0) return null;

        Part[] parts = exampleIsDate ? [Part.Value] : [Part.Value, Part.Year, Part.Month, Part.Day];
        var width = rows.Max(row => row.Sources.Count);
        foreach (var part in parts)
            for (var source = 0; source < width; source++)
            {
                var (index, chosen) = (source, part);
                if (!examples.All(row => Read(row, index, chosen, exampleIsDate) == row.Example)) continue;
                return [.. rows.Select(row => row.Example is null ? Read(row, index, chosen, exampleIsDate) : null)];
            }
        return null;
    }

    private static double? Read(FlashFillValueRow row, int source, Part part, bool exampleIsDate)
    {
        if (source >= row.Sources.Count || row.Sources[source] is not { } number) return null;
        if (exampleIsDate && number.Date is null) return null;
        if (part == Part.Value) return number.Value;
        if (number.Date is not { } date) return null;
        return part switch
        {
            Part.Year => date.Year,
            Part.Month => date.Month,
            _ => date.Day,
        };
    }
}
