using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Parsing;

public sealed class SheetNameQuoting
{
    public string Quoted(string sheetName)
    {
        ArgumentNullException.ThrowIfNull(sheetName);

        return NameLetters.IsPlain(sheetName) ? sheetName : InQuotes(sheetName);
    }

    public string QuotedInFile(string sheetName)
    {
        ArgumentNullException.ThrowIfNull(sheetName);

        return IsPlainInFile(sheetName) ? sheetName : InQuotes(sheetName);
    }

    public string QualifiedInFile(string sheetName, string reference) => $"{QuotedInFile(sheetName)}.{reference}";

    public string Qualified(string sheetName, string reference) => $"{Quoted(sheetName)}.{reference}";

    public string Displayed(string sheetName, string reference) =>
        LooksLikeCell(sheetName) ? $"'{sheetName}'!{reference}" : $"{Quoted(sheetName)}!{reference}";

    private bool LooksLikeCell(string sheetName) =>
        System.Text.RegularExpressions.Regex.IsMatch(sheetName, "^([A-Za-z]{1,3}[0-9]+|[Rr][0-9]*[Cc]?[0-9]*)$");

    private string InQuotes(string sheetName) => $"'{sheetName.Replace("'", "''", StringComparison.Ordinal)}'";

    private bool IsPlainInFile(string sheetName) =>
        sheetName.Length > 0
        && !char.IsAsciiDigit(sheetName[0])
        && sheetName.All(character => char.IsLetterOrDigit(character) || character == '_');
}
