using Avalonia;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Ribbon;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class RibbonHomeWidthTests(HeadlessDesktopSession headless)
{
    [Theory]
    [InlineData("shell.file.new.sheets", "ledger")]
    [InlineData("shell.file.new.documents", "folio")]
    [InlineData("shell.file.new.presentations", "deck")]
    public Task Bold_italic_and_underline_stay_visible_at_1280_pixels(string create, string module) => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Width = 1280;
        window.Show();
        try
        {
            var workspace = provider.GetRequiredService<IDocumentWorkspace>();
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId(create))!, workspace.Context);
            Dispatcher.UIThread.RunJobs();

            var visible = window.GetVisualDescendants().OfType<RibbonSlot>()
                .Where(slot => slot.IsEffectivelyVisible).Select(slot => slot.CommandId).ToHashSet();

            foreach (var command in new[] { "bold", "italic", "underline" })
                Assert.Contains($"{module}.format.{command}", visible);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
