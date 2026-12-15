using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.LedgerViewParts;
using PulseOffice.Testing;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ReadOnlyCellTypingTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private Workbook Workbook { get; } = Workbook.CreateDefault();

    [Fact]
    public Task Typing_in_a_read_only_sheet_says_so_and_opens_no_editor() => Session.Dispatch(() =>
    {
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var engine = provider.GetRequiredService<ICalculationEngineFactory>().Create(Workbook);
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var status = new PulseOffice.UI.Controls.Services.StatusBarService(
            TimeProvider.System, new PulseOffice.UI.Controls.Notifications.NotificationCenter(TimeProvider.System),
            new PulseOffice.UI.Controls.Notifications.NotificationHistory(TimeProvider.System));
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var workspace = new PulseOffice.Shell.DocumentWorkspace();
        var document = new PulseOffice.Shell.OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Sheets, "x", new Panel(), new UndoStack()) { IsReadOnly = true };
        workspace.Open(document);
        var selection = new SheetSelection();
        var grid = new SheetGridView(engine, presenter, new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), selection);
        var writer = new LedgerCellWriter(Workbook, engine, new UndoStack(), status, texts, workspace, grid,
            null, null, null, null);
        var editing = new LedgerCellEditing(Workbook, engine, grid, selection, new Canvas(), status, texts, writer,
            null, new AutoInput(), DesignTokens.For(InterfaceDensity.Compact));

        editing.BeginEdit("7");

        Assert.False(editing.IsEditing);
        Assert.False(editing.CellEditor.IsVisible);
        Assert.Contains(status.Segments, segment => segment.Text == texts["status.readOnly"]);

        document.IsReadOnly = false;
        editing.BeginEdit("7");
        Assert.True(editing.IsEditing);
    }, CancellationToken.None);
}
