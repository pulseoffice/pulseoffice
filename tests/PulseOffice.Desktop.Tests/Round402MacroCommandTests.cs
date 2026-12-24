using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Document.Forms;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round402MacroCommandTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "round402-macros-" + Guid.NewGuid().ToString("N"));

    public Round402MacroCommandTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private Task Run(string module, Func<ServiceProvider, CommandRegistry, Task> body) => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
            await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(
                registry.Find(new CommandId($"shell.file.new.{module}"))!, provider.GetRequiredService<IDocumentWorkspace>().Context);
            Dispatcher.UIThread.RunJobs();
            await body(provider, registry);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public Task Every_module_has_a_run_macro_command_assignable_to_a_key() => Run("sheets", (_, registry) =>
    {
        foreach (var id in new[] { "ledger.macro.run", "folio.macro.run", "deck.macro.run" })
            Assert.Equal("Alt+F8", registry.Find(new CommandId(id))?.DefaultGesture);
        return Task.CompletedTask;
    });

    [Fact]
    public Task A_document_macro_is_found_by_name_in_the_command_palette() => Run("sheets", (provider, _) =>
    {
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        ((IMacroDocument)workspace.Active!.Model!).Macros.Store(new DocumentMacro("Scrivi", MacroLanguage.JavaScript, "1"));

        var found = provider.GetRequiredService<PulseOffice.Shell.ICommandPaletteSource>().Sections("Scrivi", workspace.Context)
            .SelectMany(section => section.Items);

        Assert.Contains(found, item => item.Command.Id.Value == "ledger.macro.run.Scrivi");
        return Task.CompletedTask;
    });

    [Fact]
    public Task Folio_object_and_field_commands_name_what_they_need() => Run("documents", (provider, registry) =>
    {
        var context = provider.GetRequiredService<IDocumentWorkspace>().Context;

        Assert.Equal("palette.unavailable.noObjects", registry.Find(new CommandId("folio.object.selectNext"))!.UnavailableReasonKeyWhen!(context));
        Assert.Equal("palette.unavailable.needsField", registry.Find(new CommandId("folio.tools.updateField"))!.UnavailableReasonKeyWhen!(context));
        return Task.CompletedTask;
    });
}
