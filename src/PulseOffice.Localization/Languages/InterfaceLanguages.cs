using System.Globalization;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.Localization.Languages;

public interface IInterfaceLanguages
{
    ILanguageTable Table { get; }

    IReadOnlyList<LanguageDefinition> Offered { get; }

    UiLanguage FromSetting(string? tag);

    LanguageDefinition Definition(UiLanguage language);
}

public sealed class InterfaceLanguages(ILanguageTable table, ITextCatalogSource catalogs, Func<CultureInfo> system) : IInterfaceLanguages
{
    private readonly HashSet<string> _offered = new(catalogs.Tags, StringComparer.OrdinalIgnoreCase);

    public InterfaceLanguages(ILanguageTable table, ITextCatalogSource catalogs) : this(table, catalogs, () => CultureInfo.CurrentUICulture)
    {
    }

    public InterfaceLanguages() : this(LanguageTable.Shared, new EmbeddedTextCatalogSource())
    {
    }

    public ILanguageTable Table => table;

    public IReadOnlyList<LanguageDefinition> Offered =>
        field ??= [.. table.All.Where(IsOffered).OrderBy(definition => definition.NativeName, StringComparer.InvariantCultureIgnoreCase)];

    public UiLanguage FromSetting(string? tag) =>
        table.Find(tag) is { } definition && IsOffered(definition) ? UiLanguage.Of(definition.Tag) : UiLanguage.System;

    public LanguageDefinition Definition(UiLanguage language) =>
        Offering(language.IsSystem ? table.For(system()) : table.Nearest(language.Tag));

    private LanguageDefinition Offering(LanguageDefinition? definition)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var candidate = definition; candidate is not null && seen.Add(candidate.Tag); candidate = table.Find(candidate.Fallback))
        {
            if (IsOffered(candidate)) return candidate;
        }
        return table.Find(UiLanguage.English.Tag)!;
    }

    private bool IsOffered(LanguageDefinition definition) => _offered.Contains(definition.Tag);
}
