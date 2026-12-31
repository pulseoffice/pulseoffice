using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Testing;
using PulseOffice.UI.Theming;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.GridParts;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class GuiBatteryLinuxLTests
{
    internal static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static PlacedObject Chart(string id) => new()
    {
        Id = id,
        Anchor = new CellAddress(1, 1),
        Content = new ChartDefinition { Id = id, Type = ChartType.Column, SourceSheet = "S", SourceRange = "A1:B2" },
    };

    [Fact]
    public void An_object_no_longer_on_the_sheet_leaves_the_selection()
    {
        var announced = new List<PlacedObject?>();
        var notifications = new GridNotifications(this);
        notifications.SelectedObjectChanged += (_, placed) => announced.Add(placed);
        var selection = new GridObjectSelection(notifications, Fake<IGridSurface>());
        var kept = Chart("a");
        var removed = Chart("b");
        selection.SelectMany([kept, removed]);

        var restored = kept with { };
        selection.Retain([restored]);

        Assert.Same(restored, Assert.Single(selection.Items));
        selection.Retain([]);
        Assert.Null(selection.Last);
        Assert.Null(announced[^1]);
    }

    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static int InkedPixels(bool outlined)
    {
        var engine = new ServiceCollection().AddSheetsEngine().BuildServiceProvider()
            .GetRequiredService<ICalculationEngineFactory>().Create(Workbook.CreateDefault());
        var viewport = new GridViewport(engine, 0, () => new Size(80, 60), new PulseOffice.Sheets.UI.Outline.OutlineGutter());
        var text = new FormattedText("W", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), 40, Brushes.Black);
        using var bitmap = new RenderTargetBitmap(new PixelSize(80, 60), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext(true))
        {
            if (outlined) viewport.DrawOutlinedText(context, text, new Point(5, 2), Brushes.Black);
            else viewport.DrawText(context, text, new Point(5, 2));
        }

        var pixels = new byte[80 * 60 * 4];
        var buffer = System.Runtime.InteropServices.Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(0, 0, 80, 60), buffer, pixels.Length, 80 * 4);
            System.Runtime.InteropServices.Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(buffer);
        }

        return Enumerable.Range(0, 80 * 60).Count(index => pixels[index * 4 + 3] > 128);
    }

    [Fact]
    public Task Outlined_cell_text_is_drawn_hollow() => Session.Dispatch(() =>
    {
        var solid = InkedPixels(false);
        var hollow = InkedPixels(true);
        Assert.True(hollow > 0);
        Assert.True(hollow < solid * 0.8, $"{hollow} of {solid}");
        return Task.CompletedTask;
    }, CancellationToken.None);

    public class Answering : LedgerCommandsAuditTests.Inert
    {
        public Dictionary<string, object?> Answers { get; } = [];

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod is not null && Answers.TryGetValue(targetMethod.Name, out var answer) ? answer : base.Invoke(targetMethod, args);
    }

    internal static T Answered<T>(params (string Name, object? Value)[] answers) where T : class
    {
        var proxy = System.Reflection.DispatchProxy.Create<T, Answering>();
        foreach (var (name, value) in answers) ((Answering)(object)proxy).Answers[name] = value;
        return proxy;
    }

    [Theory]
    [InlineData("ledger.edit.compare", "compare.choose")]
    [InlineData("ledger.edit.merge", "merge.choose")]
    public async Task Compare_and_merge_choose_with_their_own_titles(string command, string titleKey)
    {
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.Italian);
        var files = Answered<PulseOffice.Platform.IFileDialogService>();
        var commands = new LedgerCompareCommands(
            Answered<IActiveSheetContext>(("get_Workbook", Workbook.CreateDefault())),
            Answered<PulseOffice.Formats.ISpreadsheetFormatRegistry>(("get_ReadableFormats", Array.Empty<PulseOffice.Formats.SpreadsheetFormat>())),
            Fake<IWorkbookComparer>(), Fake<IWorkbookMerger>(), files,
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), texts,
            Fake<Engine.Operations.IWorkbookCheckpoints>(), Fake<PulseOffice.Foundation.Identity.IUserIdentity>(), new PulseOffice.Shell.FileChooserFilters(texts));

        await commands.GetCommands().Single(definition => definition.Id.Value == command).Execute(null!, CancellationToken.None);

        var opened = ((Answering)(object)files).Log.Single(call => call.Method == "OpenFileAsync");
        Assert.Equal(texts[titleKey], opened.Arguments[0]);
    }

    [Fact]
    public async Task A_quick_chart_cascades_away_from_a_chart_at_the_same_spot()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.Objects.Add(Chart("old") with { Anchor = new CellAddress(0, 3) });
        var insertion = Answered<ISheetImageInsertion>();
        var commands = new LedgerChartCommands(Fake<ISheetFormattingService>(),
            Answered<IActiveSheetContext>(("get_Workbook", workbook), ("get_Selection", new CellRange(new CellAddress(0, 0), new CellAddress(2, 1))), ("get_Areas", new[] { new CellRange(new CellAddress(0, 0), new CellAddress(2, 1)) })),
            Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), insertion, Fake<IChartPicker>(),
            Fake<Charts.IChartSettingsMapper>(), Fake<Engine.Operations.IChartDataExtractor>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), Fake<PulseOffice.UI.Controls.Formatting.IFormatPanelOpener>(), Fake<PulseOffice.UI.Controls.Formatting.IChartPartFocus>());

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.chart.column").Execute(null!, CancellationToken.None);

        var inserted = (PlacedObject)((Answering)(object)insertion).Log.Single(call => call.Method == "Insert").Arguments[0]!;
        Assert.Equal(new CellAddress(2, 4), inserted.Anchor);
    }
}

public sealed class Round346ChartTitleTests
{
    [Theory]
    [InlineData(1, "Price")]
    [InlineData(2, null)]
    public async Task A_quick_chart_is_titled_by_its_only_series_and_never_by_its_type(int lastColumn, string? expected)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] header = ["Item", "Price", "Cost"];
        for (var column = 0; column < header.Length; column++)
        {
            sheet.SetValue(new CellAddress(0, column), PulseOffice.Sheets.Values.CellValue.Text(header[column]));
            for (var row = 1; row <= 3; row++)
                sheet.SetValue(new CellAddress(row, column), column == 0 ? PulseOffice.Sheets.Values.CellValue.Text($"Fig{row}") : PulseOffice.Sheets.Values.CellValue.Number(column + row));
        }
        var insertion = GuiBatteryLinuxLTests.Answered<ISheetImageInsertion>();
        var commands = new LedgerChartCommands(GuiBatteryLinuxLTests.Fake<ISheetFormattingService>(),
            GuiBatteryLinuxLTests.Answered<IActiveSheetContext>(("get_Workbook", workbook), ("get_Selection", new CellRange(new CellAddress(0, 0), new CellAddress(3, lastColumn))), ("get_Areas", new[] { new CellRange(new CellAddress(0, 0), new CellAddress(3, lastColumn)) })),
            GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), insertion, GuiBatteryLinuxLTests.Fake<IChartPicker>(),
            GuiBatteryLinuxLTests.Fake<Charts.IChartSettingsMapper>(), new Engine.Operations.ChartDataExtractor(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Formatting.IFormatPanelOpener>(), GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Formatting.IChartPartFocus>());

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.chart.column").Execute(null!, CancellationToken.None);

        var inserted = (PlacedObject)((GuiBatteryLinuxLTests.Answering)(object)insertion).Log.Single(call => call.Method == "Insert").Arguments[0]!;
        Assert.Equal(expected, ((PulseOffice.Charts.ChartDefinition)inserted.Content).ChartTitle);
    }
}

public sealed class Round350PivotChartTests
{
    [Fact]
    public async Task A_chart_inserted_from_a_pivot_cell_is_a_pivot_chart_over_its_output()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Pivots.Add(new PulseOffice.Sheets.Pivot.PivotDefinition
        {
            Id = "p1",
            Name = "Sales",
            SourceSheet = workbook.Sheets[0].Name,
            SourceRange = new CellRange(new CellAddress(0, 0), new CellAddress(3, 1)),
            DestinationSheet = workbook.Sheets[0].Name,
            Destination = new CellAddress(0, 5),
            OutputRange = new CellRange(new CellAddress(0, 5), new CellAddress(4, 6)),
            Fields = [],
        });
        var insertion = GuiBatteryLinuxLTests.Answered<ISheetImageInsertion>();
        var commands = new LedgerChartCommands(GuiBatteryLinuxLTests.Fake<ISheetFormattingService>(),
            GuiBatteryLinuxLTests.Answered<IActiveSheetContext>(("get_Workbook", workbook), ("get_Selection", new CellRange(new CellAddress(1, 5), new CellAddress(1, 5))), ("get_Areas", new[] { new CellRange(new CellAddress(1, 5), new CellAddress(1, 5)) })),
            GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Services.IStatusBarService>(), insertion, GuiBatteryLinuxLTests.Fake<IChartPicker>(),
            GuiBatteryLinuxLTests.Fake<Charts.IChartSettingsMapper>(), GuiBatteryLinuxLTests.Fake<Engine.Operations.IChartDataExtractor>(),
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English), GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Formatting.IFormatPanelOpener>(), GuiBatteryLinuxLTests.Fake<PulseOffice.UI.Controls.Formatting.IChartPartFocus>());
        var column = commands.GetCommands().Single(command => command.Id.Value == "ledger.chart.column");

        await column.Execute(null!, CancellationToken.None);

        Assert.True(column.RequiredSelection.HasFlag(PulseOffice.UI.Commands.SelectionKind.PivotTable));
        var chart = (PulseOffice.Charts.ChartDefinition)((PlacedObject)((GuiBatteryLinuxLTests.Answering)(object)insertion).Log.Single(call => call.Method == "Insert").Arguments[0]!).Content;
        Assert.Equal("Sales", chart.PivotSource?.PivotName);
        Assert.Equal("F1:G5", chart.SourceRange);
    }
}
