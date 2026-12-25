using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization.Languages;

namespace PulseOffice.Localization;

public static class LocalizationRegistration
{
    public static IServiceCollection AddLocalization(this IServiceCollection services, UiLanguage language = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(LanguageTable.Shared);
        services.AddSingleton<ITextCatalogSource, EmbeddedTextCatalogSource>();
        services.AddSingleton<IInterfaceLanguages>(provider =>
            new InterfaceLanguages(provider.GetRequiredService<ILanguageTable>(), provider.GetRequiredService<ITextCatalogSource>()));
        services.AddSingleton<IPluralKeys, PluralKeys>();
        services.AddSingleton<IPlainCultures, PlainCultures>();
        services.AddSingleton<ITextCatalog>(provider => new TextCatalog(
            provider.GetRequiredService<ITextCatalogSource>(), provider.GetRequiredService<IInterfaceLanguages>(), provider.GetRequiredService<IPluralKeys>(), language));
        services.AddSingleton<IDiagnosticTexts, DiagnosticTexts>();
        services.AddSingleton<ILanguageNames, InterfaceLanguageNames>();
        var system = CultureInfo.CurrentCulture;
        services.AddSingleton<IInterfaceCulture>(provider => new InterfaceCulture(
            provider.GetRequiredService<ITextCatalog>(), () => system, provider.GetRequiredService<ILanguageTable>(), provider.GetRequiredService<IPlainCultures>()));
        services.AddSingleton<IInterfaceThreadCulture, CurrentThreadCulture>();
        services.AddSingleton<IInterfaceCultureFollower, InterfaceCultureFollower>();
        return services;
    }
}
