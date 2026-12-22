using Avalonia;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Settings;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round340SettingsEntryTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Settings_chosen_from_search_name_their_module_and_focus_their_field() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var settings = provider.GetRequiredService<ISettingsService>();
        var entries = provider.GetRequiredService<ISettingsPaletteEntries>();
        var titles = settings.Definitions.Where(definition => definition.Module != ModuleKind.Shell)
            .SelectMany(definition => entries.Matching(definition.Key))
            .Select(entry => entry.TitleOverride ?? "")
            .ToList();
        Assert.NotEmpty(titles);
        Assert.DoesNotContain(titles, title => title.Contains('[', StringComparison.Ordinal) || title.Contains('⟦', StringComparison.Ordinal));

        var view = new SettingsView(provider.GetRequiredService<SettingsViewServices>(), initialSetting: ShellSettingKeys.Theme);
        Assert.NotNull(view.InitialFocus);
        Assert.IsNotType<Avalonia.Controls.TextBox>(view.InitialFocus);

        var row = new SettingRow(settings.Find(ShellSettingKeys.Theme)!, provider.GetRequiredService<SettingsViewServices>());
        PulseOffice.UI.Theming.InterfaceMetrics.SetCurrent(row.View, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact));
        Assert.Equal(0, row.ResetOpacity);
        PulseOffice.UI.Theming.InterfaceMetrics.SetCurrent(row.View, PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Touch));
        Assert.Equal(1, row.ResetOpacity);
    }, CancellationToken.None);

    [Fact]
    public Task Torn_off_windows_keep_their_own_placement_store() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        Assert.NotSame(provider.GetRequiredService<IWindowPlacementStore>(), provider.GetRequiredKeyedService<IWindowPlacementStore>(WindowPlacementStoreKeys.TornOff));
    }, CancellationToken.None);
}
