using System.Collections;
using System.Globalization;
using System.Text.Json;
using Avalonia.Media;
using PulseOffice.Foundation.Languages;
using PulseOffice.Localization;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Fonts;

public interface IInterfaceFontFallbacks
{
    void Use(string language);
}

public sealed class InterfaceFontFallbacks(ILanguageTable languages, IHostSystem host) : IReadOnlyList<FontFallback>, IInterfaceFontFallbacks
{
    private const string ResourceName = "PulseOffice.UI.Controls.InterfaceFonts.json";

    private FontFallback[] _current = [];

    public InterfaceFontFallbacks() : this(LanguageTable.Shared, new RuntimeHostSystem())
    {
    }

    public FontFallback this[int index] => _current[index];

    public int Count => _current.Length;

    public void Use(string language) =>
        _current = languages.Nearest(language) is { Script: not ("Latn" or "Cyrl" or "Grek") and var script } ? Read(script) : [];

    public IEnumerator<FontFallback> GetEnumerator() => ((IEnumerable<FontFallback>)_current).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private FontFallback[] Read(string script)
    {
        using var stream = typeof(InterfaceFontFallbacks).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Missing resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.GetProperty("fonts").TryGetProperty(script, out var fonts)) return [];
        var range = Range(document.RootElement.GetProperty("ranges").GetProperty(fonts.GetProperty("range").GetString()!).GetString()!);
        return [.. fonts.GetProperty(SystemName).EnumerateArray().Select(family => new FontFallback { FontFamily = new FontFamily(family.GetString()!), UnicodeRange = range })];
    }

    private string SystemName => host.IsWindows ? "windows" : host.IsMacOS ? "macos" : "linux";

    private static UnicodeRange Range(string written) =>
        new([.. written.Split(',').Select(segment => segment.Split('-')).Select(bounds => new UnicodeRangeSegment(CodePoint(bounds[0]), CodePoint(bounds[1])))]);

    private static int CodePoint(string hexadecimal) => int.Parse(hexadecimal, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

public interface IInterfaceFontFollower
{
    void Start();
}

public sealed class InterfaceFontFollower(IInterfaceFontFallbacks fallbacks, ITextCatalog texts) : IInterfaceFontFollower
{
    public void Start()
    {
        Apply();
        texts.LanguageChanged += (_, _) => Apply();
    }

    private void Apply() => fallbacks.Use(texts.Language.Tag);
}
