namespace PulseOffice.Sheets.Engine.Evaluation.Functions;

public interface IFunctionDescriptions
{
    string? Describe(string name, string language);
}

public sealed class FunctionDescriptions : IFunctionDescriptions
{
    private const string ResourceName = "PulseOffice.Sheets.Engine.FunctionDescriptions.txt";

    private static readonly string[] Languages = ["en", "it", "de", "es", "fr"];

    private readonly Dictionary<string, string[]> _descriptions = new(StringComparer.OrdinalIgnoreCase);

    public FunctionDescriptions()
    {
        using var stream = typeof(FunctionDescriptions).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing resource {ResourceName}.");
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            if (parts.Length != Languages.Length + 1) continue;
            _descriptions[parts[0].Trim()] = parts[1..];
        }
    }

    public string? Describe(string name, string language)
    {
        if (!_descriptions.TryGetValue(name, out var texts)) return null;
        var index = Array.IndexOf(Languages, language);
        var text = texts[index < 0 ? 0 : index];
        return text.Length > 0 ? text : texts[0];
    }
}
