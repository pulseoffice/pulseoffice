using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class SeriesDialogFormatTests
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private sealed class AnsweringDialogs(object answer) : IDialogService
    {
        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult((TResult?)answer);

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static ActiveSheetContext Attach(Workbook workbook, CellRange selection)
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
        });
        return context;
    }

    private static async Task<Workbook> Run(Action<Worksheet> seed, DataDialogs.SeriesChoice choice)
    {
        var workbook = Workbook.CreateDefault();
        seed(workbook.Sheets[0]);
        var context = Attach(workbook, new CellRange(new CellAddress(0, 0), new CellAddress(3, 0)));
        var series = new SeriesFill();
        var command = new LedgerPartialCommands(context, series, new Engine.Operations.SheetFill(), Fake<Engine.Operations.IStandardFilter>(),
                Fake<ISheetRangeFilters>(), new AnsweringDialogs(choice), Fake<IStatusBarService>(), Texts,
                Fake<Engine.Operations.ISheetDuplicator>(),
                new DataDialogs.LedgerDialogKit(Texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
                new DataDialogs.SeriesPreviewers(series), new SheetValueWrites(new Engine.Operations.SheetSnapshots()), new WorksheetTabPolicy())
            .GetCommands().Single(definition => definition.Id.Value == "ledger.fill.series");
        await command.Execute(null!, CancellationToken.None);
        return workbook;
    }

    [Fact]
    public async Task Date_series_cells_take_the_first_cell_format()
    {
        var dated = 0;
        var workbook = await Run(sheet =>
        {
            dated = sheet.Owner!.Styles.Intern(CellStyle.Default with { NumberFormatId = 14 });
            sheet.SetValue(CellAddress.First, CellValue.Number(46000));
            sheet.SetStyle(CellAddress.First, dated);
        }, new DataDialogs.SeriesChoice(true, SeriesKind.Date, SeriesDateUnit.Day, 1, null));

        var sheet = workbook.Sheets[0];
        Assert.Equal(46003, sheet[new CellAddress(3, 0)].Value.AsNumber());
        Assert.Equal(dated, sheet.StyleIdAt(new CellAddress(3, 0)));
    }

    [Fact]
    public async Task Auto_fill_continues_numbered_text()
    {
        var workbook = await Run(sheet => sheet.SetValue(CellAddress.First, CellValue.Text("item1")),
            new DataDialogs.SeriesChoice(true, SeriesKind.AutoFill, SeriesDateUnit.Day, 1, null));

        Assert.Equal("item4", workbook.Sheets[0][new CellAddress(3, 0)].Value.AsText());
    }

    [Theory]
    [InlineData(MergeHiddenContent.Move, "a b", "")]
    [InlineData(MergeHiddenContent.Keep, "a", "b")]
    [InlineData(MergeHiddenContent.Empty, "a", "")]
    public async Task Merging_cells_with_data_asks_what_to_do_with_the_hidden_contents(MergeHiddenContent answer, string first, string second)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(CellAddress.First, CellValue.Text("a"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("b"));
        var context = Attach(workbook, new CellRange(CellAddress.First, new CellAddress(0, 1)));
        var command = new LedgerMergeCommands(context, new Engine.Operations.SheetMerge(), new Engine.Operations.SheetSnapshots(), Texts, new AnsweringDialogs(answer))
            .GetCommands().Single(definition => definition.Id.Value == "ledger.merge.cells");

        await command.Execute(null!, CancellationToken.None);

        Assert.Equal(first, sheet[CellAddress.First].Value.AsText());
        Assert.Equal(second, sheet[new CellAddress(0, 1)].Value.AsText());
        Assert.Single(sheet.Merges.All);
    }

    [Fact]
    public void The_format_brush_applies_once_on_the_next_selection_and_escape_cancels_it()
    {
        var brush = new SheetFormatBrush();
        var applied = 0;
        var cancelled = 0;
        brush.Arm(() => applied++, () => cancelled++);
        brush.SelectionEnded();
        brush.SelectionEnded();
        brush.Arm(() => applied++, () => cancelled++);
        brush.Disarm();

        Assert.Equal((1, 1), (applied, cancelled));
        Assert.False(brush.IsArmed);
    }

    [Fact]
    public void The_copy_frame_shows_on_its_own_sheet_only_until_cleared()
    {
        var workbook = Workbook.CreateDefault();
        workbook.AddSheet("Other");
        var marquee = new SheetCopyMarquee();
        var range = new CellRange(CellAddress.First, new CellAddress(1, 1));

        marquee.Mark(workbook, workbook.Sheets[0], [range]);

        Assert.Equal([range], marquee.AreasOn(workbook, 0));
        Assert.Empty(marquee.AreasOn(workbook, 1));
        marquee.Clear();
        Assert.Empty(marquee.AreasOn(workbook, 0));
    }

    [Fact]
    public async Task The_copy_frame_goes_when_something_else_is_published()
    {
        var workbook = Workbook.CreateDefault();
        var exchange = new PulseOffice.Exchange.ObjectExchange([], new PulseOffice.Exchange.MemoryExchangeClipboard(),
            new PulseOffice.Exchange.JsonExchangeSerializer(new PulseOffice.Exchange.LoadedExchangeTypeCatalog(), new PulseOffice.Exchange.ExchangeContentGuard()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PulseOffice.Exchange.ObjectExchange>.Instance);
        var marquee = new SheetCopyMarquee(() => exchange);
        var range = new CellRange(CellAddress.First, new CellAddress(1, 1));

        marquee.Mark(workbook, workbook.Sheets[0], [range]);
        await exchange.PublishAsync(new PulseOffice.Exchange.ExchangePackage { Id = "own" }, TestContext.Current.CancellationToken);
        Assert.Equal([range], marquee.AreasOn(workbook, 0));

        await exchange.PublishAsync(new PulseOffice.Exchange.ExchangePackage { Id = "other" }, TestContext.Current.CancellationToken);
        Assert.Empty(marquee.AreasOn(workbook, 0));
    }

    [Fact]
    public async Task The_copy_frame_goes_when_another_application_replaced_the_clipboard()
    {
        var workbook = Workbook.CreateDefault();
        var clipboard = new PulseOffice.Exchange.MemoryExchangeClipboard();
        var exchange = new PulseOffice.Exchange.ObjectExchange([], clipboard,
            new PulseOffice.Exchange.JsonExchangeSerializer(new PulseOffice.Exchange.LoadedExchangeTypeCatalog(), new PulseOffice.Exchange.ExchangeContentGuard()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PulseOffice.Exchange.ObjectExchange>.Instance);
        var activations = new PulseOffice.Shell.AppActivations();
        var marquee = new SheetCopyMarquee(() => exchange, activations);
        var range = new CellRange(CellAddress.First, new CellAddress(1, 1));
        marquee.Mark(workbook, workbook.Sheets[0], [range]);
        await exchange.PublishAsync(new PulseOffice.Exchange.ExchangePackage { Id = "own" }, TestContext.Current.CancellationToken);

        activations.Raise();
        Assert.Equal([range], marquee.AreasOn(workbook, 0));

        await clipboard.WriteAsync([new PulseOffice.Exchange.ExchangeRepresentation(PulseOffice.Exchange.ExchangeFlavor.Text, new byte[] { 65 })], TestContext.Current.CancellationToken);
        activations.Raise();
        Assert.Empty(marquee.AreasOn(workbook, 0));
    }
}
