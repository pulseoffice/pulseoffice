using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Engine.Localization;

public sealed record FormulaEntry(string Canonical, bool Parses);

public interface IFormulaLocalization
{
    FormulaEntry Enter(string typed, string language);

    string ToCanonical(string typed, string language);

    string ToDisplay(string canonical, string language);

    string Translate(string typed, string fromLanguage, string toLanguage);

    FormulaPunctuation Punctuation(string language);

    string FunctionName(string canonicalName, string language);
}

public sealed class FormulaLocalization(
    IFormulaExpressionParser parser,
    IFunctionNameVocabulary vocabulary,
    IFormulaPunctuationConvention punctuation,
    IFormulaTextTranslator translator) : IFormulaLocalization
{
    public FormulaLocalization(IFormulaExpressionParser parser, IFunctionNameVocabulary vocabulary)
        : this(parser, vocabulary, new FormulaPunctuationConvention(), new FormulaTextTranslator()) { }

    public FormulaPunctuation Punctuation(string language) => punctuation.For(Language(language));

    public string FunctionName(string canonicalName, string language) => vocabulary.ToLanguage(canonicalName, Language(language));

    public string ToCanonical(string typed, string language)
    {
        ArgumentNullException.ThrowIfNull(typed);
        if (!typed.StartsWith('=')) return typed;
        var canonical = Canonical(typed, Language(language));
        return _readability.Reads(canonical) ? canonical : typed;
    }

    public FormulaEntry Enter(string typed, string language)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var local = Language(language);
        var canonical = Canonical(typed, local);
        if (_readability.Reads(canonical)) return new FormulaEntry(canonical, true);

        var completed = Canonical(typed.TrimEnd() + _closing.MissingAtEnd(typed.TrimEnd()), local);
        return _readability.Reads(completed) ? new FormulaEntry(completed, true) : new FormulaEntry(typed, false);
    }

    private readonly FormulaClosing _closing = new();

    private readonly FormulaReadability _readability = new(parser);

    private string Canonical(string typed, string local) =>
        translator.ToCanonical(typed, punctuation.For(local), name => vocabulary.ToCanonical(name, local).ToUpperInvariant(), name => CanonicalLogical(name, local), Errors(local));

    private IErrorNames Errors(string local) => new CultureErrorNames(local);

    public string ToDisplay(string canonical, string language)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        if (!canonical.StartsWith('=')) return canonical;
        var local = Language(language);
        return translator.ToLocal(canonical, punctuation.For(local), name => vocabulary.ToLanguage(name, local), name => LocalLogical(name, local), Errors(local));
    }

    public string Translate(string typed, string fromLanguage, string toLanguage)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var from = Language(fromLanguage);
        var to = Language(toLanguage);
        if (!typed.StartsWith('=') || from == to) return typed;
        var canonical = Canonical(typed, from);
        return ToDisplay(canonical, to);
    }

    private string CanonicalLogical(string name, string language)
    {
        var canonical = vocabulary.ToCanonical(name.ToUpperInvariant(), language).ToUpperInvariant();
        return IsLogical(canonical) ? canonical : name;
    }

    private string LocalLogical(string name, string language) =>
        !SaysEnglishLogicals(language) && IsLogical(name.ToUpperInvariant()) ? vocabulary.ToLanguage(name.ToUpperInvariant(), language) : name;

    private bool SaysEnglishLogicals(string language) => vocabulary.ToLanguage("TRUE", language) == "TRUE";

    private bool IsLogical(string canonicalName) => canonicalName is "TRUE" or "FALSE";

    private string Language(string language) =>
        string.IsNullOrWhiteSpace(language) ? "en" : language;
}
