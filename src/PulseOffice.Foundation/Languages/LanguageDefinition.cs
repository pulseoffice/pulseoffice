namespace PulseOffice.Foundation.Languages;

public sealed record LanguageDefinition(
    string Tag,
    string NativeName,
    string EnglishName,
    string Region,
    string Script,
    bool IsRightToLeft,
    IPluralRule Plural,
    IReadOnlyList<string> Aliases,
    string? Fallback);
