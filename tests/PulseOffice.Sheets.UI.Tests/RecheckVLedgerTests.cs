using Avalonia.Controls;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.CellFormat;
using PulseOffice.Sheets.UI.GridParts.Painting;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.TextFormat;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class RecheckVLedgerTests
{
    private sealed class Answering(object answer) : IDialogService
    {
        public bool IsDialogOpen => false;
        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default) => Task.FromResult((TResult?)answer);
        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;
        public void Close(object? result) { }
    }

    [Fact]
    public async Task Subtotals_that_would_split_an_array_formula_are_refused()
    {
        var scene = new Round206Scene();
        string[] names = ["Name", "a", "b", "c"];
        for (var row = 0; row < names.Length; row++)
        {
            scene.Sheet.SetValue(new CellAddress(row, 0), CellValue.Text(names[row]));
            scene.Sheet.SetValue(new CellAddress(row, 1), CellValue.Number(row));
        }
        scene.Engine.SetArrayFormula(new SheetCell(0, Round206Scene.A("C2")), new CellRange(Round206Scene.A("C2"), Round206Scene.A("C4")), "=B2:B4*2");
        scene.Selection = new CellRange(Round206Scene.A("A1"), Round206Scene.A("C4"));
        var status = new Round206Status();
        var answers = new Dictionary<string, object>
        {
            ["group"] = 0, ["then1"] = 0, ["then2"] = 0, ["header"] = true, ["replace"] = true, ["outline"] = true, ["breaks"] = false, ["below"] = true,
            ["values"] = (IReadOnlyList<Dialogs.SubtotalColumnChoice>)[new Dialogs.SubtotalColumnChoice(2, 0)],
        };
        var commands = new LedgerToolCommands(scene.Context, new SheetSnapshots(), new SheetSubtotals(), Round206Scene.Fake<ITextToColumns>(),
            new Answering(answers), status, new SheetEditGuard(), Round206Scene.Fake<ISheetSortGate>(), Round206Scene.Fake<Dialogs.IValidationRules>(),
            new ValidationPlacement(), Round206Scene.Fake<Dialogs.ISheetReferenceSources>(), Round206Scene.Fake<Dialogs.ISheetReferenceReader>(),
            Round206Scene.Texts, null!, null!, Round206Scene.Fake<DataDialogs.ILedgerDialogProbes>(), Round206Scene.Fake<ISheetRangeFilters>(),
            new Round206FixedOverwritePrompt(false));

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.data.subtotals").Execute(null!, CancellationToken.None);

        Assert.Equal([Round206Scene.Texts["status.structure.arrays"]], status.Messages);
        Assert.False(scene.History.CanUndo);
        Assert.Equal("b", scene.Text("A3"));
    }

    [Fact]
    public void Leaving_a_sheet_leaves_its_selected_object()
    {
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var workbook = Workbook.CreateDefault();
        var other = workbook.AddSheet("Other");
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var grid = new SheetGridView(provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook), presenter,
            new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), new SheetSelection());
        var placed = new PlacedObject { Id = "s", Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }, Anchor = CellAddress.First };
        workbook.Sheets[0].Objects.Add(placed);
        grid.SelectObject(placed);
        grid.Refresh();
        Assert.Same(placed, grid.SelectedObject);

        grid.SheetIndex = 0;
        Assert.Same(placed, grid.SelectedObject);
        grid.SheetIndex = 1;
        Assert.Null(grid.SelectedObject);

        grid.SelectObject(placed);
        workbook.AddSheet("Third");
        workbook.RemoveSheet(other);
        grid.Refresh();
        Assert.Null(grid.SelectedObject);
    }

    [Theory]
    [InlineData(CellHorizontalAlignment.General, true, CellHorizontalAlignment.Right)]
    [InlineData(CellHorizontalAlignment.General, false, CellHorizontalAlignment.General)]
    [InlineData(CellHorizontalAlignment.Center, true, CellHorizontalAlignment.Center)]
    public void The_preview_cell_places_a_number_as_the_sheet_does(CellHorizontalAlignment chosen, bool number, CellHorizontalAlignment placed)
    {
        var preview = new CellAlignmentPreview("489") { SampleIsNumber = number };
        preview.Show(CellStyle.Default with { Horizontal = chosen });

        Assert.Equal(placed, preview.Placed);
    }

    [Fact]
    public void The_font_sample_is_enlarged_and_still_follows_the_size()
    {
        var layout = new CellFontSampleLayout(new CharacterSampleLayout());

        Assert.True(layout.DisplaySize(10) >= 20);
        Assert.True(layout.DisplaySize(18) > layout.DisplaySize(12));
    }

    [Theory]
    [InlineData(PaletteVariant.Light)]
    [InlineData(PaletteVariant.Dark)]
    [InlineData(PaletteVariant.HighContrast)]
    public void Selected_headers_read_at_text_contrast(PaletteVariant variant)
    {
        var contrast = new WcagColorContrast();
        var accent = new ReadableAccentPalette(contrast).For(Color.Parse("#16A34A"), variant).Fill;
        var header = Palette.Colors(variant)[Palette.Keys.SurfaceSunken];
        var painter = new GridHeaderPainter(null!, null!, null!, contrast);

        Assert.True(contrast.Ratio(painter.SelectedInk(accent, header), painter.SelectedBackground(accent, header)) >= 4.5);
    }
}
