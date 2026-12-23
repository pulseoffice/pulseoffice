using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round384CatalogKeyTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Every_command_title_and_menu_ribbon_or_context_group_has_a_catalog_key() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var catalog = new TextCatalog(UiLanguage.English);
        var english = catalog.KeysIn(UiLanguage.English).ToHashSet(StringComparer.Ordinal);

        var missing = registry.StructureKeys()
            .Concat(registry.All.Select(command => command.TitleKey))
            .Where(key => !english.Contains(key))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.Empty(missing);
        Assert.Contains("context.slide.layout", registry.StructureKeys());
    }, CancellationToken.None);
}
