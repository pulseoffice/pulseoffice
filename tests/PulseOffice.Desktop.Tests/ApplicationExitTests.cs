using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop;
using PulseOffice.Settings;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ApplicationExitTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-exit-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Exit_flushes_settings_once_and_a_second_exit_does_not_touch_the_disposed_provider()
    {
        var path = Path.Combine(_folder, "settings.json");
        var services = new ServiceCollection()
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(SettingScope.User, path, TimeProvider.System, NullLogger<JsonSettingsStore>.Instance))
            .BuildServiceProvider();
        services.GetRequiredService<ISettingsStore>().Set("exit.flag", true);
        var exit = new ApplicationExit(services);

        exit.Run();
        exit.Run();

        Assert.Contains("exit.flag", File.ReadAllText(path), StringComparison.Ordinal);
    }
}
