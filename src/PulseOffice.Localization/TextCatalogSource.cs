using System.IO.Compression;
using System.Resources;
using System.Text.Json;

namespace PulseOffice.Localization;

public interface ITextCatalogSource
{
    IReadOnlyCollection<string> Tags { get; }

    IReadOnlyDictionary<string, string> Read(UiLanguage language);
}

public sealed class EmbeddedTextCatalogSource : ITextCatalogSource
{
    private const string Prefix = "PulseOffice.Localization.Resources.";
    private const string Suffix = ".json.gz";
    private const int InitialBytes = 1 << 20;
    private const int InitialTexts = 12_500;

    public IReadOnlyCollection<string> Tags { get; } =
        [.. typeof(EmbeddedTextCatalogSource).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal) && name.EndsWith(Suffix, StringComparison.Ordinal))
            .Select(name => name[Prefix.Length..^Suffix.Length])];

    public IReadOnlyDictionary<string, string> Read(UiLanguage language)
    {
        using var stream = typeof(EmbeddedTextCatalogSource).Assembly.GetManifestResourceStream(Prefix + language.Tag + Suffix)
            ?? throw new MissingManifestResourceException($"Missing text catalog for language '{language.Tag}'.");
        using var json = new GZipStream(stream, CompressionMode.Decompress);
        using var text = new MemoryStream(InitialBytes);
        json.CopyTo(text);
        return Texts(new Utf8JsonReader(text.GetBuffer().AsSpan(0, (int)text.Length)));
    }

    private static Dictionary<string, string> Texts(Utf8JsonReader reader)
    {
        var texts = new Dictionary<string, string>(InitialTexts, StringComparer.Ordinal);
        var key = string.Empty;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.PropertyName) key = reader.GetString()!;
            else if (reader.TokenType == JsonTokenType.String) texts[key] = reader.GetString()!;
        }
        return texts;
    }
}
