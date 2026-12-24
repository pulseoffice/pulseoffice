using System.Globalization;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Formatting;

public interface IErrorNames
{
    string Name(CellError error);

    CellError? Parse(string text);

    (CellError Error, int Length)? At(string text, int index);
}

public sealed class CultureErrorNames(CultureInfo culture) : IErrorNames
{
    private static readonly CellError[] Order =
    [
        CellError.Null, CellError.DivideByZero, CellError.Value, CellError.Reference, CellError.Name,
        CellError.Number, CellError.NotAvailable, CellError.Spill, CellError.Calc,
    ];

    private static readonly Dictionary<string, string[]> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en"] = ["#NULL!", "#DIV/0!", "#VALUE!", "#REF!", "#NAME?", "#NUM!", "#N/A", "#SPILL!", "#CALC!"],
        ["it"] = ["#NULLO!", "#DIV/0!", "#VALORE!", "#RIF!", "#NOME?", "#NUM!", "#N/D", "#ESPANDI!", "#CALC!"],
        ["de"] = ["#NULL!", "#DIV/0!", "#WERT!", "#BEZUG!", "#NAME?", "#ZAHL!", "#NV", "#ÜBERLAUF!", "#BERECHNUNG!"],
        ["fr"] = ["#NUL!", "#DIV/0!", "#VALEUR!", "#REF!", "#NOM?", "#NOMBRE!", "#N/A", "#PROPAGATION!", "#CALC!"],
        ["es"] = ["#¡NULO!", "#¡DIV/0!", "#¡VALOR!", "#¡REF!", "#¿NOMBRE?", "#¡NUM!", "#N/A", "#¡DESBORDAMIENTO!", "#¡CALC!"],
    };

    private string[] Local => Names.GetValueOrDefault(culture.TwoLetterISOLanguageName, Names["en"]);

    public string Name(CellError error)
    {
        var index = Array.IndexOf(Order, error == CellError.Circular ? CellError.Value : error);
        return index < 0 ? string.Empty : Local[index];
    }

    public (CellError Error, int Length)? At(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var names in (string[][])[Local, Names["en"]])
        {
            var found = Enumerable.Range(0, names.Length)
                .Where(position => string.Compare(text, index, names[position], 0, names[position].Length, StringComparison.OrdinalIgnoreCase) == 0)
                .Select(position => ((CellError Error, int Length)?)(Order[position], names[position].Length))
                .FirstOrDefault();
            if (found is { } match && (index + match.Length >= text.Length || !char.IsLetterOrDigit(text[index + match.Length - 1]) || !char.IsLetterOrDigit(text[index + match.Length])))
                return match;
        }
        return null;
    }

    public CellError? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        foreach (var names in (string[][])[Local, Names["en"]])
        {
            var index = Array.FindIndex(names, name => string.Equals(name, trimmed, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) return Order[index];
        }
        return null;
    }
}
