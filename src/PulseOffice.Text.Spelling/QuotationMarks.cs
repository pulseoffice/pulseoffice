using System.Collections.Frozen;
using System.Resources;
using System.Text.Json;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.Text.Spelling;

public readonly record struct QuotationPair(char Open, char Close);

public sealed record LanguageQuotationMarks(QuotationPair Double, QuotationPair Single)
{
    public char Apostrophe { get; init; } = '\u2019';

    public bool Spaced { get; init; }

    public bool KeepsMarksInsideWords { get; init; }

    public IReadOnlySet<string> ElidedWords { get; init; } = FrozenSet<string>.Empty;
}

public interface IQuotationMarks
{
    LanguageQuotationMarks For(string? language);
}

public sealed class QuotationMarks : IQuotationMarks
{
    private const string ResourceName = "PulseOffice.Text.Spelling.QuotationMarks.json";

    private static readonly LanguageQuotationMarks Usual = new(new('\u201C', '\u201D'), new('\u2018', '\u2019'));

    private static readonly Lazy<FrozenDictionary<string, LanguageQuotationMarks>> Loaded = new(Load);

    public LanguageQuotationMarks For(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return Usual;
        var written = language.Trim().Replace('_', '-');
        if (Loaded.Value.TryGetValue(written, out var exact)) return exact;
        return LanguageTable.Shared.Nearest(written) is { } known && Loaded.Value.TryGetValue(known.Tag, out var marks) ? marks : Usual;
    }

    private static FrozenDictionary<string, LanguageQuotationMarks> Load()
    {
        using var stream = typeof(QuotationMarks).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new MissingManifestResourceException($"Missing resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().ToFrozenDictionary(entry => entry.Name, entry => Read(entry.Value), StringComparer.OrdinalIgnoreCase);
    }

    private static LanguageQuotationMarks Read(JsonElement entry)
    {
        var marks = new LanguageQuotationMarks(Pair(entry, "double"), Pair(entry, "single"))
        {
            Spaced = Holds(entry, "spaced"),
            KeepsMarksInsideWords = Holds(entry, "insideWords"),
        };
        if (entry.TryGetProperty("apostrophe", out var apostrophe)) marks = marks with { Apostrophe = apostrophe.GetString()![0] };
        return entry.TryGetProperty("elided", out var elided)
            ? marks with { ElidedWords = elided.EnumerateArray().Select(word => word.GetString()!).ToFrozenSet(StringComparer.OrdinalIgnoreCase) }
            : marks;
    }

    private static bool Holds(JsonElement entry, string name) => entry.TryGetProperty(name, out var value) && value.GetBoolean();

    private static QuotationPair Pair(JsonElement entry, string name)
    {
        var marks = entry.GetProperty(name).GetString()!;
        return new QuotationPair(marks[0], marks[1]);
    }
}
