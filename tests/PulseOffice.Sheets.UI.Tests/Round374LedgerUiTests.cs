using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI.GridParts.Painting;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round374LedgerUiTests
{
    private static readonly ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private sealed class NoDialogs : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) => Task.FromResult(default(TResult));

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private sealed class RecordingPasswords : PulseOffice.UI.Controls.Prompts.IProtectionPasswordFields
    {
        public bool? Lifting { get; private set; }

        public IReadOnlyList<FormField> For(bool lifting)
        {
            Lifting = lifting;
            return [];
        }
    }

    private static (Workbook Workbook, ActiveSheetContext Context) Scene()
    {
        var workbook = Workbook.CreateDefault();
        var context = new ActiveSheetContext();
        context.Attach(new SheetTarget
        {
            Workbook = workbook,
            SheetIndex = 0,
            History = new UndoStack(),
            Engine = Engines.Create(workbook),
            Selection = () => CellRange.Single(CellAddress.First),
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
        });
        return (workbook, context);
    }

    [Fact]
    public async Task Flash_fill_fills_the_column_in_one_undo_step()
    {
        var (workbook, context) = Scene();
        var sheet = workbook.Sheets[0];
        string[] names = ["Mario Rossi", "Anna Bianchi", "Luca Verdi"];
        for (var row = 0; row < names.Length; row++) sheet.SetValue(new CellAddress(row, 1), CellValue.Text(names[row]));
        sheet.SetValue(CellAddress.First, CellValue.Text("Mario"));
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(System.Globalization.CultureInfo.InvariantCulture, DateTime.FromOADate));
        var command = new LedgerFlashFillCommands(context, new FlashFill(new SheetRegions(), new FlashFillInference(), presenter, new FlashFillValues(), new PulseOffice.Sheets.FilterColumnDates()),
            new SheetSnapshots(), new SheetEditGuard(), Fake<IStatusBarService>(), Texts).GetCommands().Single();

        Assert.Equal("Ctrl+E", command.DefaultGesture);
        await command.Execute(null!, CancellationToken.None);

        Assert.Equal("Anna", sheet.GetValue(new CellAddress(1, 0)).AsText());
        Assert.Equal("Luca", sheet.GetValue(new CellAddress(2, 0)).AsText());
        context.History!.Undo();
        Assert.True(sheet.GetValue(new CellAddress(1, 0)).IsEmpty);
    }

    [Fact]
    public async Task Unlocking_a_range_asks_for_the_current_password()
    {
        var (workbook, context) = Scene();
        workbook.Sheets[0].Protection = new SheetProtection
        {
            IsEnabled = true,
            AllowedRanges = [new AllowedEditRange("Prices", [CellRange.Single(CellAddress.First)], new PortableProtectionKeys().Create("pw"))],
        };
        var passwords = new RecordingPasswords();
        var command = new LedgerSheetCommands(context, new NoDialogs(), Fake<IStatusBarService>(), Texts,
                new SheetDuplicator(), Fake<ISheetRenaming>(), new ChartSheetReferences(), new WorksheetTabPolicy(),
                new DataDialogs.LedgerDialogKit(Texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
                Fake<IRibbonPaletteBuilder>(), passwordFields: passwords)
            .GetCommands().Single(item => item.Id.Value == "ledger.worksheet.unlockRange");

        await command.Execute(null!, CancellationToken.None);

        Assert.True(passwords.Lifting);
    }

    [Fact]
    public void The_change_source_field_has_a_browse_button_when_a_chooser_is_given()
    {
        var kit = new DataDialogs.LedgerDialogKit(Texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter());

        Assert.True(new DataDialogs.WorkbookLinksView(kit, [], _ => Task.FromResult<string?>("b.xlsx")).BrowseButton.IsVisible);
        Assert.False(new DataDialogs.WorkbookLinksView(kit, []).BrowseButton.IsVisible);
    }

    [Fact]
    public void The_names_panel_hint_does_not_promise_an_OK_button() =>
        Assert.DoesNotContain("OK", Texts["names.manage.explanation"], StringComparison.Ordinal);

    [Fact]
    public void The_area_outside_the_printed_pages_reads_as_dimmed() =>
        Assert.True(GridOverlayPainter.OutsidePagesOpacity >= 0.8);
}
