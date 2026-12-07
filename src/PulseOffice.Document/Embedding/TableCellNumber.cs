namespace PulseOffice.Document.Embedding;

public sealed record TableCellNumber(int Row, int Column, double Value, string? FormatCode, string Shown)
{
    public bool Shows(object? value) => value switch
    {
        double number => number.Equals(Value),
        float or decimal or int or long or short or byte => Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture).Equals(Value),
        _ => false,
    };
}
