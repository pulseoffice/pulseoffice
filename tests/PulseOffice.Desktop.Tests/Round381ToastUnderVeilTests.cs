using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round381ToastUnderVeilTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Toasts_sit_inside_the_dialog_host_content_under_the_veil() => headless.Session.Dispatch(async () =>
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, TestTemp.CreateFolder("toast-381-").FullName);
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var main = provider.GetRequiredService<ShellWindow>();
        main.Show();
        Dispatcher.UIThread.RunJobs();

        var host = main.GetVisualDescendants().OfType<NotificationToastHost>().Single();
        var dialogs = main.GetVisualDescendants().OfType<DialogHost>().First();
        Assert.True(dialogs.IsVisualAncestorOf(host));
        Assert.Same(host.GetVisualParent(), dialogs.Content);
        main.Close();
    }, CancellationToken.None);
}
