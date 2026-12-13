using System.Globalization;

namespace PulseOffice.Localization;

public interface ILanguageNames
{
    string? Localized(string tag);
}

public sealed class InterfaceLanguageNames(ITextCatalog texts) : ILanguageNames
{
    private static readonly Lock CultureDataGate = new();

    private readonly Dictionary<string, string?> _names = new(StringComparer.OrdinalIgnoreCase);
    private UiLanguage? _language;

    public string? Localized(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        lock (CultureDataGate)
        {
            var language = texts.Language.Resolve();
            if (_language != language)
            {
                _names.Clear();
                _language = language;
            }

            if (_names.TryGetValue(tag, out var known)) return known;
            return _names[tag] = Read(tag, CultureInfo.GetCultureInfo(language.ToCode()));
        }
    }

    private string? Read(string tag, CultureInfo interfaceCulture)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            culture.ClearCachedData();
            CultureInfo.CurrentUICulture = interfaceCulture;
            var named = new CultureInfo(tag);
            var name = named.DisplayName;
            return name.Length == 0 || name.Equals(named.Name, StringComparison.OrdinalIgnoreCase) || name.StartsWith("Unknown", StringComparison.Ordinal) ? null : name;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
        finally
        {
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
