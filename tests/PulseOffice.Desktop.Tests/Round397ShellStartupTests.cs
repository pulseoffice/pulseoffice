using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round397ShellStartupTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task The_production_start_refreshes_the_surfaces_after_a_command() => headless.Session.Dispatch(async () =>
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var startup = new ShellStartup(provider);
        var (registry, window) = startup.ComposeHeadless();
        window.Show();
        var before = startup.Surfaces.Refreshes;

        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(
            registry.Find(new CommandId("shell.file.new.sheets"))!, provider.GetRequiredService<IDocumentWorkspace>().Context);
        Dispatcher.UIThread.RunJobs();

        Assert.True(startup.Surfaces.Refreshes > before);
        startup.Surfaces.Stop();
        window.Close();
        provider.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IScrollBarAutomationNames>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IContentAutomationNames>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IAutomationNameChanges>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Accessibility.ILiveAnnouncements>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Accessibility.IStepButtonAutomationNames>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Services.IContextMenuKeyRouting>().Attach().Dispose();
        provider.GetRequiredService<PulseOffice.UI.Controls.Services.IInterfaceArrowKeys>().Attach().Dispose();
    }, CancellationToken.None);
}
