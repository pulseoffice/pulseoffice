using System.Collections.Concurrent;
using System.Globalization;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.Sheets.Engine.Localization;

public sealed record FormulaPunctuation(char Argument, char ArrayColumn, char ArrayRow, char Decimal, char Sheet = '.')
{
    public bool ArrayRowIsSemicolon => ArrayRow == ';';
}

public interface IFormulaPunctuationConvention
{
    FormulaPunctuation Canonical { get; }

    FormulaPunctuation For(string language);

    bool IsEnglish(string language);
}

public sealed class FormulaPunctuationConvention(ILanguageTable languages) : IFormulaPunctuationConvention
{
    private const string DecimalComma = ",";

    private readonly FormulaPunctuation _english = new(',', ',', ';', '.', '!');
    private readonly FormulaPunctuation _continental = new(';', ';', '|', ',', '!');
    private readonly ConcurrentDictionary<string, bool> _decimalCommas = new(StringComparer.OrdinalIgnoreCase);

    public FormulaPunctuationConvention() : this(LanguageTable.Shared)
    {
    }

    public FormulaPunctuation Canonical { get; } = new(';', ';', '|', '.');

    public FormulaPunctuation For(string language) => IsEnglish(language) ? _english : _continental;

    public bool IsEnglish(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        return !_decimalCommas.GetOrAdd(language, WritesDecimalComma);
    }

    private bool WritesDecimalComma(string language) =>
        languages.Nearest(language) is { } known && CultureInfo.GetCultureInfo(known.Region).NumberFormat.NumberDecimalSeparator == DecimalComma;
}
