using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class JoinToastOriginTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task A_notification_of_the_focused_window_carries_that_window_scope() => headless.Session.Dispatch(async () =>
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, TestTemp.CreateFolder("toast-origin-").FullName);
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var main = provider.GetRequiredService<ShellWindow>();
        var origin = provider.GetRequiredService<INotificationOrigin>();

        Assert.Same(main.Scope, origin.Current);

        var second = (ShellWindow)provider.GetRequiredService<IShellWindowFactory>().Create();
        Assert.NotSame(main.Scope, second.Scope);
        second.Close();
        main.Close();
    }, CancellationToken.None);
}
