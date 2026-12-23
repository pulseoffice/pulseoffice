using PulseOffice.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round366GoalSeekTests(HeadlessDesktopSession headless)
{
    private sealed class Cells : PulseOffice.UI.Controls.IReferenceSource
    {
        public bool IsValid(string text) => text.Length > 0;

        public PulseOffice.UI.Controls.References.IReferencePicker? Picker => null;
    }

    [Fact]
    public Task A_pristine_dialog_hides_its_fault_and_an_unsolvable_target_cannot_be_applied() => headless.Session.Dispatch(async () =>
    {
        await using var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var workbook = new Workbook();
        workbook.AddSheet("Dati");
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook);
        engine.SetValue(new SheetCell(0, new CellAddress(0, 0)), CellValue.Number(1));
        engine.SetFormula(new SheetCell(0, new CellAddress(1, 0)), "A1*A1-10");
        var view = new GoalSeekView(provider.GetRequiredService<LedgerDialogKit>(), provider.GetRequiredService<ILedgerDialogProbes>().GoalSeek(engine, 0),
            "A2", new Cells(), provider.GetRequiredService<PulseOffice.UI.Controls.Preview.IDebounceTimerFactory>());
        var window = new Window { Width = 900, Height = 700, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(view.CanConfirm);
        Assert.False(view.ShowsProblem);

        view.VariableCell.Text = "A1";
        view.Target.Text = "-20";
        Dispatcher.UIThread.RunJobs();
        _ = view.Solution;

        Assert.False(view.CanConfirm);
        window.Close();
    }, CancellationToken.None);
}
