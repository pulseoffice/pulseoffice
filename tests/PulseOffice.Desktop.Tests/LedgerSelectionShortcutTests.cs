using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LedgerSelectionShortcutTests : IDisposable
{
    private readonly UiThreadSession Session;

    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-shortcuts-" + Guid.NewGuid().ToString("N"));

    public LedgerSelectionShortcutTests(HeadlessDesktopSession headless)
    {
        Session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    [Fact]
    public Task Nessuna_scorciatoia_di_fabbrica_e_riservata_dal_sistema() => Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var parser = new GestureChordParser();

        foreach (var (reserved, choice) in new (IReservedShortcuts, PulseOffice.UI.Commands.Shortcuts.IDefaultGestureChoice)[]
        {
            (ReservedShortcutTable.ForSystem(macOS: true), new PulseOffice.UI.Commands.Shortcuts.MacDefaultGestureChoice()),
            (ReservedShortcutTable.ForSystem(macOS: false), new PulseOffice.UI.Commands.Shortcuts.PcDefaultGestureChoice()),
        })
        {
            var clashes = registry.All
                .Where(command => choice.Choose(command) is { } gesture && parser.Parse(gesture) is { } chord && reserved.IsReserved(chord))
                .Select(command => $"{command.Id.Value} {choice.Choose(command)}")
                .ToList();
            Assert.Empty(clashes);
        }
    }, CancellationToken.None);

    [Fact]
    public Task Maiuscolo_spazio_seleziona_la_riga_senza_scrivere_nella_cella() => Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.sheets"))!, workspace.Context);
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        var sheet = provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>();

        window.KeyPress(Key.Space, RawInputModifiers.Shift, PhysicalKey.Space, " ");
        window.KeyTextInput(" ");
        window.KeyRelease(Key.Space, RawInputModifiers.Shift, PhysicalKey.Space, " ");
        Dispatcher.UIThread.RunJobs();
        var selection = sheet.Selection;
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(CellAddress.MaxColumns - 1, selection.End.Column);
        Assert.True(sheet.Workbook!.Sheets[0].GetValue(new CellAddress(0, 0)).IsEmpty);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Page_keys_change_sheet_and_scroll_columns_and_entry_keys_fill_and_break_lines() => Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        try
        {
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var executor = provider.GetRequiredService<CommandExecutor>();
        await executor.ExecuteAsync(registry.Find(new CommandId("shell.file.new.sheets"))!, workspace.Context);
        var sheet = provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>();
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        if (sheet.Workbook!.Sheets.Count < 2) await executor.ExecuteAsync(registry.Find(new CommandId("ledger.worksheet.insert"))!, workspace.Context);
        Press(Key.Home, RawInputModifiers.Control, PhysicalKey.Home);
        ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)workspace.Active!.View).FocusDocument();
        Dispatcher.UIThread.RunJobs();
        var first = sheet.SheetIndex;

        void Press(Key key, RawInputModifiers modifiers, PhysicalKey physical, string? text = null)
        {
            window.KeyPress(key, modifiers, physical, text);
            if (text is not null && modifiers is RawInputModifiers.None or RawInputModifiers.Shift) window.KeyTextInput(text);
            window.KeyRelease(key, modifiers, physical, text);
            Dispatcher.UIThread.RunJobs();
        }

        Press(Key.PageUp, RawInputModifiers.Control, PhysicalKey.PageUp);
        Assert.Equal(first - 1, sheet.SheetIndex);
        Press(Key.PageDown, RawInputModifiers.Control, PhysicalKey.PageDown);
        Assert.Equal(first, sheet.SheetIndex);

        Press(Key.PageDown, RawInputModifiers.Alt, PhysicalKey.PageDown);
        Assert.True(sheet.Selection.Start.Column > 0);
        Press(Key.PageUp, RawInputModifiers.Alt, PhysicalKey.PageUp);
        Assert.Equal(0, sheet.Selection.Start.Column);

        Press(Key.Right, RawInputModifiers.Shift, PhysicalKey.ArrowRight);
        Press(Key.X, RawInputModifiers.None, PhysicalKey.X, "x");
        Press(Key.Enter, RawInputModifiers.Control, PhysicalKey.Enter);
        var cells = sheet.Workbook!.Sheets[first];
        Assert.Equal("x", cells.GetValue(new CellAddress(0, 0)).ToString());
        Assert.Equal("x", cells.GetValue(new CellAddress(0, 1)).ToString());

        Press(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown);
        Press(Key.D1, RawInputModifiers.None, PhysicalKey.Digit1, "1");
        Press(Key.Enter, RawInputModifiers.Alt, PhysicalKey.Enter);
        Press(Key.D2, RawInputModifiers.None, PhysicalKey.Digit2, "2");
        Press(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter);
        Assert.Equal("1\n2", cells.GetValue(new CellAddress(1, 0)).ToString());
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
