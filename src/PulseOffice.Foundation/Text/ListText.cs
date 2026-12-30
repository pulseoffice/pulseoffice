namespace PulseOffice.Foundation.Text;

public interface IListText
{
    string[] Items(string? text);

    string[] ByCommas(string? text);

    string[] BySemicolons(string? text);

    string[] Words(string? text);
}

public sealed class ListText : IListText
{
    private const StringSplitOptions Trimmed = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

    private readonly char[] _commas = [',', '\u060C', '\uFF0C', '\u3001'];
    private readonly char[] _semicolons = [';', '\u061B', '\uFF1B'];

    public string[] Items(string? text) => (text ?? string.Empty).Split([.. _commas, .. _semicolons], Trimmed);

    public string[] ByCommas(string? text) => (text ?? string.Empty).Split(_commas, Trimmed);

    public string[] BySemicolons(string? text) => (text ?? string.Empty).Split(_semicolons, Trimmed);

    public string[] Words(string? text) => (text ?? string.Empty).Split([' ', '\u3000', .. _commas, .. _semicolons], Trimmed);
}
