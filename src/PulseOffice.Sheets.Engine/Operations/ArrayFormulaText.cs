namespace PulseOffice.Sheets.Engine.Operations;

public interface IArrayFormulaText
{
    string Braced(string formula);

    string Unbraced(string text);
}

public sealed class ArrayFormulaText : IArrayFormulaText
{
    public string Braced(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        return "{" + formula + "}";
    }

    public string Unbraced(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.StartsWith("{=", StringComparison.Ordinal) && text.EndsWith('}') ? text[1..^1] : text;
    }
}
