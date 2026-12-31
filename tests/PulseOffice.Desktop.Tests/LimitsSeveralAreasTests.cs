using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Charts;
using PulseOffice.Desktop.Composition;
using PulseOffice.Settings;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.Values;
using PulseOffice.Shell;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LimitsSeveralAreasTests : IDisposable
{
    private readonly UiThreadSession _session;

    private readonly string _dataHome = Path.Combine(TestTemp.Root, "pulseoffice-areas-" + Guid.NewGuid().ToString("N"));

    public LimitsSeveralAreasTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        TestDataHome.Restore();
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private static CellRange R(string text)
    {
        Assert.True(CellRange.TryParseA1(text, out var range));
        return range;
    }

    private static CellAddress A(string text) => R(text).Start;

    [Fact]
    public Task Commands_act_on_every_selected_area_or_say_why_not() => _session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        Assert.All(provider.GetRequiredService<ILedgerAreaUses>().Declared.Keys, id => Assert.NotNull(registry.Find(new CommandId(id))));

        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var executor = provider.GetRequiredService<CommandExecutor>();
        Task<CommandOutcome> Run(string id) => executor.ExecuteAsync(registry.Find(new CommandId(id))!, workspace.Context);
        await Run("shell.file.new.sheets");
        Dispatcher.UIThread.RunJobs();
        var context = provider.GetRequiredService<IActiveSheetContext>();
        var workbook = context.Workbook!;
        var sheet = workbook.Sheets[context.SheetIndex];
        void Put(string cell, object value) => context.Engine!.SetValue(new SheetCell(context.SheetIndex, A(cell)),
            value is string text ? CellValue.Text(text) : CellValue.Number(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture)));
        void Choose(string areas) => context.SelectAreas([.. areas.Split(' ').Select(R)]);
        bool Bold(string cell) => workbook.Styles.Get(sheet.StyleIdAt(A(cell))).Font.Bold;
        try
        {
            Choose("A1:B2 D4");
            await Run("ledger.format.bold");
            Assert.True(Bold("A1") && Bold("B2") && Bold("D4") && !Bold("C3"));
            context.History!.Undo();
            Assert.False(Bold("A1") || Bold("D4"));

            Choose("A5 A8:A9");
            await Run("ledger.layout.hideRows");
            Assert.True(sheet.Layout.IsRowHidden(4) && sheet.Layout.IsRowHidden(7) && sheet.Layout.IsRowHidden(8) && !sheet.Layout.IsRowHidden(5));
            Assert.Equal("A5 A8:A9", string.Join(' ', context.Areas.OrderBy(area => area.Start.Row)));
            context.History!.Undo();
            Assert.False(sheet.Layout.IsRowHidden(4) || sheet.Layout.IsRowHidden(7));

            var steps = context.History!.StatePoint;
            var refused = await Run("ledger.data.sortAscending");
            Assert.Equal(CommandOutcomeKind.Refused, refused.Kind);
            Assert.Same(steps, context.History.StatePoint);

            Put("A1", "Month"); Put("A2", "Jan"); Put("A3", "Feb");
            Put("B1", "Cost"); Put("B2", 5); Put("B3", 6);
            Put("C1", "Sales"); Put("C2", 7); Put("C3", 8);
            Choose("A1:A3 C1:C3");
            await Run("ledger.chart.column");
            var chart = Assert.IsType<ChartDefinition>(Assert.Single(sheet.Objects).Content);
            var series = Assert.Single(chart.SeriesSources!);
            Assert.EndsWith("C2:C3", series.Values!, StringComparison.Ordinal);
            Assert.EndsWith("A2:A3", series.Categories!, StringComparison.Ordinal);
            context.SelectObject(null);

            Choose("A1:A3 C1:C3");
            await Run("ledger.clipboard.copy");
            context.SelectRange(R("F1"));
            await Run("ledger.clipboard.paste");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Sales", sheet.GetValue(A("G1")).ToString());
            Assert.Equal(8, sheet.GetValue(A("G3")).AsNumber());

            Choose("A1 A3");
            await Run("ledger.sheet.deleteRows");
            Assert.Equal("Jan", sheet.GetValue(A("A1")).ToString());
            Assert.True(sheet.GetValue(A("A2")).IsEmpty);

            Choose("A1:B2 D4");
            var uncopied = await Run("ledger.clipboard.copy");
            Assert.NotEqual(CommandOutcomeKind.Ran, uncopied.Kind);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Fact]
    public Task The_primary_key_adds_and_takes_away_areas_with_the_mouse_and_points_unions_in_formulas() => _session.Dispatch(async () =>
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
        var context = provider.GetRequiredService<IActiveSheetContext>();
        var grid = window.GetVisualDescendants().OfType<SheetGridView>().Single(view => view.IsEffectivelyVisible);
        var primary = PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary == KeyModifiers.Meta ? RawInputModifiers.Meta : RawInputModifiers.Control;
        Point Of(string cell) => grid.TranslatePoint(grid.CellBounds(A(cell)).Center, window)!.Value;
        void Drag(string from, string to, RawInputModifiers modifiers)
        {
            window.MouseDown(Of(from), MouseButton.Left, modifiers);
            if (from != to) window.MouseMove(Of(to), modifiers | RawInputModifiers.LeftMouseButton);
            window.MouseUp(Of(to), MouseButton.Left, modifiers);
            Dispatcher.UIThread.RunJobs();
        }
        try
        {
            Drag("A1", "B2", RawInputModifiers.None);
            Drag("D4", "D6", primary);
            Assert.Equal("A1:B2 D4:D6", string.Join(' ', context.Areas));
            Drag("D5", "D6", primary);
            Assert.Equal("A1:B2 D4", string.Join(' ', context.Areas));

            Drag("E1", "E1", RawInputModifiers.None);
            window.KeyTextInput("=SUM(");
            Dispatcher.UIThread.RunJobs();
            Drag("A1", "B2", RawInputModifiers.None);
            Drag("D4", "D4", primary);
            window.KeyTextInput(")");
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("=SUM(A1:B2;D4)", context.Workbook!.Sheets[context.SheetIndex][A("E1")].Formula);
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);
}
