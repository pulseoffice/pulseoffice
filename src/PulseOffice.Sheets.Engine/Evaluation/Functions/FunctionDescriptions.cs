using PulseOffice.Foundation.Languages;

namespace PulseOffice.Sheets.Engine.Evaluation.Functions;

public interface IFunctionDescriptions
{
    string? Describe(string name, string language);
}

public sealed class FunctionDescriptions(ILanguageTable languages) : IFunctionDescriptions
{
    private const string EnglishTag = "en";

    private readonly LanguageResources<Dictionary<string, string>> _descriptions = new(
        typeof(FunctionDescriptions).Assembly, "PulseOffice.Sheets.Engine.FunctionDescriptions.", ".txt",
        stream => new KeyedLines().Read(stream).ToDictionary(StringComparer.OrdinalIgnoreCase), languages);

    public FunctionDescriptions() : this(LanguageTable.Shared)
    {
    }

    public string? Describe(string name, string language) =>
        _descriptions.For(language)?.GetValueOrDefault(name) ?? _descriptions.For(EnglishTag)?.GetValueOrDefault(name);
}
