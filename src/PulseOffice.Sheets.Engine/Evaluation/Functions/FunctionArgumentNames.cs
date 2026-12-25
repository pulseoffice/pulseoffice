using PulseOffice.Foundation.Languages;

namespace PulseOffice.Sheets.Engine.Evaluation.Functions;

public interface IFunctionArgumentNames
{
    bool Knows(string argument, string language);

    string Localize(string argument, string language);
}

public sealed class FunctionArgumentNames(ILanguageTable languages) : IFunctionArgumentNames
{
    private readonly LanguageResources<Dictionary<string, string>> _names = new(
        typeof(FunctionArgumentNames).Assembly, "PulseOffice.Sheets.Engine.FunctionArgumentNames.", ".txt",
        stream => new KeyedLines().Read(stream).ToDictionary(StringComparer.OrdinalIgnoreCase), languages);

    public FunctionArgumentNames() : this(LanguageTable.Shared)
    {
    }

    public bool Knows(string argument, string language)
    {
        ArgumentNullException.ThrowIfNull(argument);
        return _names.For(language)?.ContainsKey(Stem(argument)) == true;
    }

    public string Localize(string argument, string language)
    {
        ArgumentNullException.ThrowIfNull(argument);
        var stem = Stem(argument);
        return stem.Length > 0 && _names.For(language)?.GetValueOrDefault(stem) is { } name ? name + argument[stem.Length..] : argument;
    }

    private static string Stem(string argument) => argument.TrimEnd("0123456789".ToCharArray());
}
