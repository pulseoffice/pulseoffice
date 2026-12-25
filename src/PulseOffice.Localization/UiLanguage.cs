using System.Globalization;

namespace PulseOffice.Localization;

public readonly record struct UiLanguage
{
    private const string SystemTag = "system";

    private readonly string? _tag;

    private UiLanguage(string? tag) => _tag = tag;

    public static UiLanguage System => default;

    public static UiLanguage English => new("en");

    public static UiLanguage Italian => new("it");

    public static UiLanguage German => new("de");

    public static UiLanguage Spanish => new("es");

    public static UiLanguage French => new("fr");

    public string Tag => _tag ?? SystemTag;

    public bool IsSystem => _tag is null;

    public static UiLanguage Of(string tag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        return string.Equals(tag, SystemTag, StringComparison.OrdinalIgnoreCase) ? default : new UiLanguage(tag);
    }

    public static UiLanguage Of(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.Name.Length == 0 ? English : Of(culture.Name);
    }

    public static explicit operator UiLanguage(string tag) => Of(tag);

    public override string ToString() => Tag;
}
