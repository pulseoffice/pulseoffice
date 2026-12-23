using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round378LedgerUiTests
{
    private static readonly ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>();

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static ActiveSheetContext Context(Workbook workbook, CellRange selection, Func<bool>? commit = null)
    {
        var context = new ActiveSheetContext();
        context.Attach(new SheetTarget
        {
            Workbook = workbook,
            SheetIndex = 0,
            History = new UndoStack(),
            Engine = Engines.Create(workbook),
            Selection = () => selection,
            WriteSelection = _ => { },
            ReadViewOption = _ => false,
            WriteViewOption = (_, _) => { },
            Refresh = () => { },
            FreezePanes = (_, _) => { },
            SplitPanes = (_, _) => { },
            ReadPanesSplit = () => false,
            ApplyRowFilter = (_, _) => { },
            ReadZoom = () => 1,
            WriteZoom = _ => { },
            ReadSelectedObject = () => null,
            ReadSelectedObjects = () => [],
            WriteSelectedObjects = _ => { },
            SelectSheet = _ => { },
            WriteSelectedObject = _ => { },
            CommitEntry = commit,
        });
        return context;
    }

    [Fact]
    public void A_new_name_typed_in_the_name_box_names_the_selection_in_one_undo_step()
    {
        var workbook = Workbook.CreateDefault();
        var context = Context(workbook, new CellRange(new CellAddress(0, 6), new CellAddress(1, 6)));
        var source = new Panels.LedgerNameSource(context, Fake<IDialogService>(), Fake<IStatusBarService>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), new DefinedNameRules(),
            Fake<Engine.Evaluation.INameAnchoring>(), Fake<Dialogs.ISheetReferenceSources>(), new SheetRangeReferences(), new DefinedNameRenaming(),
            Fake<Engine.Localization.IFormulaLocalization>(), new Engine.Parsing.FormulaParser());

        Assert.True(source.Define("pere"));
        Assert.EndsWith("$G$1:$G$2", workbook.FindName("pere")!.Expression, StringComparison.Ordinal);
        Assert.False(source.Define("pere"));
        Assert.False(source.Define("A 1"));

        context.History!.Undo();
        Assert.Null(workbook.FindName("pere"));
    }

    [Fact]
    public async Task Flash_fill_commits_the_example_still_being_typed_first()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] names = ["Mario Rossi", "Anna Bianchi", "Luca Verdi"];
        for (var row = 0; row < names.Length; row++) sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
        var context = Context(workbook, CellRange.Single(new CellAddress(0, 1)), () =>
        {
            sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Mario"));
            return true;
        });
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(System.Globalization.CultureInfo.InvariantCulture, DateTime.FromOADate));
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var command = new LedgerFlashFillCommands(context,
            new FlashFill(new SheetRegions(), new FlashFillInference(), presenter, new FlashFillValues(), new FilterColumnDates()),
            new SheetSnapshots(), new SheetEditGuard(),
            System.Reflection.DispatchProxy.Create<IStatusBarService, LedgerCommandsAuditTests.Inert>(), texts).GetCommands().Single();

        await command.Execute(null!, CancellationToken.None);

        Assert.Equal("Anna", sheet.GetValue(new CellAddress(1, 1)).AsText());
    }
}
