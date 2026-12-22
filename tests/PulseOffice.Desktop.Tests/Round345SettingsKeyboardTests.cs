using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Settings;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round345SettingsKeyboardTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task The_settings_sections_are_one_tab_stop() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var view = new SettingsView(provider.GetRequiredService<SettingsViewServices>());
        var window = new Window { Width = 900, Height = 700, Content = view };
        window.Show();

        var navigation = view.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("settingsNav")).Parent!;

        Assert.Equal(Avalonia.Input.KeyboardNavigationMode.Once, Avalonia.Input.KeyboardNavigation.GetTabNavigation((Avalonia.Input.InputElement)navigation));
        window.Close();
    }, CancellationToken.None);
}
