using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Scripting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class ScriptFacadeTests
{
    private readonly ServiceProvider _provider;

    private IServiceCollection Services() => new ServiceCollection()
        .AddSheetsEngine()
        .AddSingleton<Engine.Operations.ISheetSnapshots, Engine.Operations.SheetSnapshots>()
        .AddSingleton<Engine.Operations.ISheetFilter, Engine.Operations.SheetFilterService>()
        .AddSingleton<Engine.Operations.IRangeFilterEvaluator, Engine.Operations.RangeFilterEvaluator>()
        .AddSingleton<ISheetRangeFilters, SheetRangeFilters>()
        .AddSingleton<Engine.Operations.IScenarioManager, Engine.Operations.ScenarioManager>()
        .AddSingleton<Engine.Operations.ISheetStructure, Engine.Operations.SheetStructure>()
        .AddSingleton<Engine.Operations.ISheetSort, Engine.Operations.SheetSorter>()
        .AddSingleton<Engine.Operations.ISheetMerge, Engine.Operations.SheetMerge>()
        .AddSingleton<IScriptSheetEdits, ScriptSheetEdits>()
        .AddSingleton<IScriptReferences, ScriptReferences>()
        .AddSingleton<IScriptColors, ScriptColors>()
                .AddSingleton<PulseOffice.Sheets.IArrayFormulaParts, PulseOffice.Sheets.ArrayFormulaParts>()
                .AddSingleton<IScriptProtection, ScriptProtection>()
                .AddSingleton<PulseOffice.Sheets.Engine.Operations.IValidationPlacement, PulseOffice.Sheets.Engine.Operations.ValidationPlacement>()
                .AddSingleton<ISheetEditGuard, SheetEditGuard>()
        .AddSingleton<IScriptOutput, NullOutput>()
        .AddSingleton<IScriptValueText>(new ScriptValueText(new ScriptExecutionPermissions()))
        .AddSingleton<PulseOffice.Scripting.IScriptExecutionPermissions, PulseOffice.Scripting.ScriptExecutionPermissions>()
        .AddSingleton<PulseOffice.Scripting.IScriptFileReader, PulseOffice.Scripting.ScriptFileReader>()
        .AddSingleton<PulseOffice.Scripting.IScriptInsertableFiles, PulseOffice.Scripting.ScriptInsertableFiles>()
        .AddSingleton<PulseOffice.UI.Controls.Objects.IRasterImageFiles, UnusedRasterImageFiles>()
        .AddSingleton<PulseOffice.Drawing.Assets.IImageExtents, PulseOffice.Drawing.Assets.ImageExtents>()
        .AddSingleton<IScriptValueFormatter, MeasurementScriptFormatter>()
        .AddSingleton<IScriptValueFormatter, LedgerScriptFormatter>()
        .AddSingleton<IScriptModelDescription, ScriptModelDescription>()
        .AddSingleton<Engine.Operations.IDefinedNameRules, Engine.Operations.DefinedNameRules>()
        .AddSingleton<PulseOffice.Foundation.Identity.IUserIdentity, PulseOffice.Foundation.Identity.SystemUserIdentity>()
        .AddSingleton<Engine.Operations.IChartDataExtractor>(new Engine.Operations.ChartDataExtractor(
            new Engine.Operations.CanonicalSeriesNames(), new Engine.Operations.RawChartCellText(), new SelectionWorkArea()))
        .AddSingleton<PulseOffice.Sheets.Formatting.INumberFormatter>(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.GetCultureInfo("it-IT"), serial => new DateTime(1899, 12, 30).AddDays(serial)))
        .AddSingleton<PulseOffice.Sheets.Formatting.ICellPresenter, PulseOffice.Sheets.Formatting.CellPresenter>()
        .AddSingleton<PulseOffice.Localization.ITextCatalog>(_texts)
        .AddSingleton<IActiveSheetContext>(_context)
        .AddSingleton<PulseOffice.Document.Forms.IFormControlCatalog, PulseOffice.Document.Forms.FormControlCatalog>()
        .AddSingleton<PulseOffice.UI.Controls.Forms.IFormControlNaming, PulseOffice.UI.Controls.Forms.FormControlNaming>()
        .AddSingleton<IScriptDispatcher>(new ReadOnlyGuardedDispatcher(new DirectDispatcher(), () => _readOnly))
        .AddSingleton<ISheetScriptDispatcher, SheetScriptDispatcher>();

    private readonly PulseOffice.Localization.TextCatalog _texts = new(PulseOffice.Localization.UiLanguage.English);
    private readonly Workbook _workbook = Workbook.CreateDefault();
    private readonly UndoStack _history = new();
    private readonly ActiveSheetContext _context = new();
    private bool _readOnly;

    public ScriptFacadeTests()
    {
        _provider = Services().BuildServiceProvider();

        _context.Attach(new SheetTarget
        {
            Workbook = _workbook,
            SheetIndex = 0,
            History = _history,
            Engine = _provider.GetRequiredService<ICalculationEngineFactory>().Create(_workbook),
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
    }

    private Worksheet Sheet => _workbook.Sheets[0];

    private T Create<T>() => ActivatorUtilities.CreateInstance<T>(_provider);

    [Fact]
    public void LeMacroLeggonoEScrivonoLaFormulaNellaLinguaDellInterfaccia()
    {
        var sheet = Create<SheetFacade>();

        sheet.SetFormulaLocal("A1", "=SUM({1,2;3,4},0.5)");
        Assert.Equal("=SUM({1;2|3;4};0.5)", sheet.Formula("A1"));
        Assert.Equal("=SUM({1,2;3,4},0.5)", sheet.FormulaLocal("A1"));

        _texts.Use(PulseOffice.Localization.UiLanguage.Italian);
        Assert.Equal("=SOMMA({1;2|3;4};0,5)", sheet.FormulaLocal("A1"));
        sheet.SetFormulaLocal("A2", "SOMMA(1,5;2)");
        Assert.Equal("=SUM(1.5;2)", sheet.Formula("A2"));
    }

    [Fact]
    public void ReadRestituisceIlTestoComeSiVedeNellaCella()
    {
        var sheet = Create<SheetFacade>();
        sheet.Write("A1", 1.5);
        sheet.Write("A2", "testo");

        Assert.Equal("1,5", sheet.Read("A1"));
        Assert.Equal("testo", sheet.Read("A2"));
        Assert.Equal(string.Empty, sheet.Read("A3"));
    }

    [Fact]
    public void Read_shows_formula_results_of_a_read_only_document()
    {
        var sheet = Create<SheetFacade>();
        sheet.Write("B1", 42.0);
        sheet.SetFormula("A1", "=B1*2");
        sheet.SetFormula("A2", "=\"x\"&B1");
        _readOnly = true;

        Assert.Equal("84", sheet.Read("A1"));
        Assert.Equal("x42", sheet.Read("A2"));
        Assert.Equal(84, sheet.Number("A1"));
    }

    [Fact]
    public void UnRiferimentoNonValidoDaErroreInveceDiNonFareNulla()
    {
        var sheet = Create<SheetFacade>();

        Assert.ThrowsAny<ArgumentException>(() => sheet.Read("pippo"));
        Assert.ThrowsAny<ArgumentException>(() => sheet.Write("pippo", 1.0));
        Assert.ThrowsAny<ArgumentException>(() => sheet.Bold("A1:", true));
        Assert.ThrowsAny<ArgumentException>(() => sheet.Range(""));
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void LeMacroNonAggiungonoNeTolgonoOggettiNeScenariSuUnFoglioProtetto()
    {
        var sheet = Create<SheetFacade>();
        var scenarios = Create<ScenarioFacade>();
        var shape = sheet.AddShape("Rectangle", "B2");
        scenarios.Capture("Base", "A1:A2");
        Sheet.Protection = new SheetProtection { IsEnabled = true };

        Assert.Throws<InvalidOperationException>(() => sheet.AddShape("Rectangle", "C3"));
        Assert.Throws<InvalidOperationException>(() => sheet.AddChart("A1:A2", "Bar", "D4"));
        Assert.Throws<InvalidOperationException>(() => sheet.RemoveObject(shape));
        Assert.Throws<InvalidOperationException>(() => scenarios.Capture("Altro", "A1:A2"));
        Assert.Throws<InvalidOperationException>(() => scenarios.Remove("Base"));
        Assert.Single(Sheet.Objects);
        Assert.Single(Sheet.Scenarios);
    }

    [Fact]
    public void AShapeTooLargeForTheSheetIsRefusedInsteadOfOverflowing()
    {
        var sheet = Create<SheetFacade>();

        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.AddShape("Rectangle", "B2", 1e12, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.AddShape("Rectangle", "B2", 20, double.PositiveInfinity));
        Assert.Empty(Sheet.Objects);
    }

    [Fact]
    public void Scenario_list_reports_name_comment_range_and_stored_cells()
    {
        var sheet = Create<SheetFacade>();
        var scenarios = Create<ScenarioFacade>();
        sheet.Write("A1", 1.0);
        sheet.Write("A2", 2.0);
        scenarios.Capture("Base", "A1:A2", "first");

        using var list = System.Text.Json.JsonDocument.Parse(scenarios.List());
        var item = Assert.Single(list.RootElement.EnumerateArray());
        Assert.Equal("Base", item.GetProperty("name").GetString());
        Assert.Equal("first", item.GetProperty("comment").GetString());
        Assert.Equal("A1:A2", item.GetProperty("range").GetString()!.Replace("$", string.Empty));
        Assert.Equal(2, item.GetProperty("cells").GetInt32());
    }

    [Fact]
    public void ApplicareUnoScenarioSiAnnulla()
    {
        var sheet = Create<SheetFacade>();
        var scenarios = Create<ScenarioFacade>();
        sheet.Write("A1", 1.0);
        Assert.True(scenarios.Capture("Base", "A1:A1"));
        sheet.Write("A1", 5.0);
        Assert.True(scenarios.Apply("Base"));
        Assert.Equal(1, sheet.Number("A1"));

        _history.Undo();

        Assert.Equal(5, sheet.Number("A1"));
    }

    [Fact]
    public void IlFiltroNonSiCambiaInSolaLettura()
    {
        var filter = Create<FilterFacade>();
        Assert.True(filter.Activate("A1:B5"));
        _readOnly = true;

        Assert.Throws<InvalidOperationException>(() => filter.ByCondition(1, ">3"));
        Assert.Empty(Sheet.AutoFilter.Filters);
    }

    [Fact]
    public void UnaConvalidaSuUnaParteSostituisceSoloQuellaParte()
    {
        var validation = Create<ValidationFacade>();
        Assert.True(validation.AddWholeNumber("A1:A10", 1, 10));
        Assert.True(validation.AddList("A3:A4", ["x", "y"]));

        Assert.Equal(3, validation.Count);
        Assert.Equal(ValidationKind.List, Sheet.Validations.Single(rule => rule.Range.Contains(new CellAddress(2, 0))).Kind);

        Assert.Equal(1, validation.Clear("A1:A2"));
        Assert.DoesNotContain(Sheet.Validations, rule => rule.Range.Contains(new CellAddress(0, 0)));
        Assert.Contains(Sheet.Validations, rule => rule.Range.Contains(new CellAddress(9, 0)) && rule.Kind == ValidationKind.WholeNumber);
    }

    [Fact]
    public void UnRiferimentoNonValidoNonCancellaTutteLeConvalide()
    {
        var validation = Create<ValidationFacade>();
        Assert.True(validation.AddWholeNumber("A1:A3", 1, 10));

        Assert.ThrowsAny<ArgumentException>(() => validation.Clear("zz"));
        Assert.Equal(1, validation.Count);

        Assert.Equal(1, validation.Clear());
        _history.Undo();
        Assert.Equal(1, validation.Count);
    }

    [Fact]
    public void UnConfrontoSconosciutoERifiutato()
    {
        var rules = Create<FormatRuleFacade>();

        Assert.ThrowsAny<ArgumentException>(() => rules.AddCondition("A1:A3", "maggiorissimo", "3"));
        Assert.Empty(Sheet.ConditionalRules);
    }

    [Fact]
    public void LeMacroImpostanoLeDeviazioniStandardDellaMedia()
    {
        var rules = Create<FormatRuleFacade>();

        Assert.True(rules.AddCondition("A1:A9", "aboveAverage", "2"));
        Assert.True(rules.AddCondition("A1:A9", "belowAverage", string.Empty));

        Assert.Equal(2, Sheet.ConditionalRules[0].StandardDeviations);
        Assert.Equal(0, Sheet.ConditionalRules[1].StandardDeviations);
        Assert.ThrowsAny<ArgumentException>(() => rules.AddCondition("A1:A9", "aboveAverage", "4"));
        Assert.ThrowsAny<ArgumentException>(() => rules.AddCondition("A1:A9", "aboveAverage", "-1"));
        Assert.Equal(2, rules.Count);
    }

    [Fact]
    public void LeMacroUsanoGliOperatoriNuovi()
    {
        var rules = Create<FormatRuleFacade>();

        Assert.True(rules.AddCondition("A1:A9", "date", "thisWeek", "#FFEB84"));
        Assert.True(rules.AddCondition("A1:A9", "topPercent", "20"));
        Assert.True(rules.AddCondition("A1:A9", "duplicate", string.Empty));
        Assert.True(rules.AddCondition("A1:A9", "belowAverage", string.Empty));
        Assert.True(rules.AddCondition("A1:A9", "notContains", "x"));
        Assert.True(rules.AddDataBar("B1:B9", "#5B9BD5", "#C00000", gradient: false));

        var added = Sheet.ConditionalRules;
        Assert.Equal(DatePeriod.ThisWeek, added[0].DatePeriod);
        Assert.Equal(ConditionOperator.DateIs, added[0].Operator);
        Assert.Equal(["20"], added[1].Operands);
        Assert.Equal(ConditionOperator.TopPercent, added[1].Operator);
        Assert.Equal(ConditionOperator.Duplicate, added[2].Operator);
        Assert.Empty(added[2].Operands);
        Assert.Equal(ConditionOperator.BelowAverage, added[3].Operator);
        Assert.Equal(ConditionOperator.NotContainsText, added[4].Operator);
        Assert.Equal("#C00000", added[5].NegativeBarColorHex);
        Assert.False(added[5].Bar.Gradient);

        Assert.ThrowsAny<ArgumentException>(() => rules.AddCondition("A1:A9", "date", "someday"));
        Assert.ThrowsAny<ArgumentException>(() => rules.AddCondition("A1:A9", "topPercent", "120"));
        Assert.Equal(6, rules.Count);
    }

    [Fact]
    public void LettureESpostamentiFuoriMisuraSonoRifiutati()
    {
        var sheet = Create<SheetFacade>();

        Assert.ThrowsAny<ArgumentException>(() => sheet.Range("A1:Z1048576"));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.HideRows(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.RowHeight(1, double.NaN));
    }

    [Fact]
    public void Row_heights_and_column_widths_beyond_what_the_dialog_allows_are_refused()
    {
        var sheet = Create<SheetFacade>();

        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.RowHeight(1, 1e9));
        Assert.Throws<ArgumentOutOfRangeException>(() => sheet.ColumnWidth(1, 501));
        sheet.RowHeight(1, 500);
    }

    [Fact]
    public void Texts_longer_than_a_cell_holds_are_refused_and_change_nothing()
    {
        var sheet = Create<SheetFacade>();
        var tooLong = new string('x', 32_768);

        Assert.ThrowsAny<ArgumentException>(() => sheet.Write("A1", tooLong));
        Assert.ThrowsAny<ArgumentException>(() => sheet.WriteRange("A1", [[tooLong]]));
        Assert.ThrowsAny<ArgumentException>(() => sheet.Comment("A1", tooLong));
        Assert.True(sheet.IsEmpty("A1"));

        sheet.Write("A1", "ab");
        sheet.Write("A2", "ab");
        Assert.ThrowsAny<ArgumentException>(() => sheet.Replace("b", new string('y', 32_767)));
        Assert.Equal("ab", sheet.Read("A1"));
        Assert.Equal("ab", sheet.Read("A2"));
        Assert.Equal(2, sheet.Replace("b", "c"));
    }

    [Fact]
    public void SelezionareSiPuoAncheInSolaLettura()
    {
        var sheet = Create<SheetFacade>();
        _readOnly = true;

        sheet.Select("B2");
        Assert.Throws<InvalidOperationException>(() => sheet.Write("A1", 1.0));
    }

    [Fact]
    public void UnireLeCelleSiAnnulla()
    {
        var sheet = Create<SheetFacade>();

        Assert.True(sheet.Merge("A1:B2"));
        Assert.NotEmpty(Sheet.Merges.All);
        _history.Undo();
        Assert.Empty(Sheet.Merges.All);
    }

    [Fact]
    public void Agent_readers_describe_a_cell_with_style_comment_link_and_merge()
    {
        var sheet = Create<SheetFacade>();
        var cells = Create<CellsFacade>();
        sheet.Write("A1", 12.5);
        sheet.Bold("A1");
        sheet.Comment("A1", "check");
        Assert.True(cells.SetHyperlink("A1", "https://example.org", "tip"));
        sheet.Merge("A1:B1");

        var info = System.Text.Json.Nodes.JsonNode.Parse(cells.Info("A1"))!;

        Assert.Equal(12.5, info["Value"]!.GetValue<double>());
        Assert.True(info["Style"]!["Font"]!["Bold"]!.GetValue<bool>());
        Assert.Equal("check", info["Comment"]!["Text"]!.GetValue<string>());
        Assert.Equal("https://example.org", info["Hyperlink"]!.GetValue<string>());
        Assert.Equal("A1:B1", info["MergedRange"]!.GetValue<string>());
        Assert.ThrowsAny<ArgumentException>(() => cells.SetHyperlink("A2", "javascript:alert(1)"));
    }

    [Fact]
    public void Agent_rows_are_one_based_in_millimetres_and_hiding_columns_undoes()
    {
        var sheet = Create<SheetFacade>();
        var cells = Create<CellsFacade>();
        sheet.RowHeight(2, 10);
        var rows = System.Text.Json.Nodes.JsonNode.Parse(cells.Rows(2, 1))!.AsArray();
        Assert.Equal(2, rows[0]!["Row"]!.GetValue<int>());
        Assert.Equal(10, rows[0]!["Millimetres"]!.GetValue<double>(), 0);

        Assert.True(cells.HideColumns(3));
        Assert.True(Sheet.Layout.IsColumnHidden(2));
        _history.Undo();
        Assert.False(Sheet.Layout.IsColumnHidden(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => cells.Rows(0, 1));
    }

    [Fact]
    public void Objects_are_listed_in_drawing_order()
    {
        var objects = Create<ObjectsFacade>();
        foreach (var (id, order) in new[] { ("Front", 1), ("Back", 0) })
            Sheet.Objects.Add(new PlacedObject { Id = id, ZOrder = order, Anchor = new PulseOffice.Sheets.Addressing.CellAddress(0, 0), Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = id, Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle } });

        var listed = System.Text.Json.Nodes.JsonNode.Parse(objects.List())!.AsArray();

        Assert.Equal(["Back", "Front"], listed.Select(node => node!["Id"]!.GetValue<string>()));
    }

    [Fact]
    public void Agent_charts_are_listed_with_type_and_series_and_their_edits_undo()
    {
        var sheet = Create<SheetFacade>();
        var objects = Create<ObjectsFacade>();
        sheet.WriteRange("A1", [["", "North", "South"], ["Q1", 1.0, 2.0], ["Q2", 3.0, 4.0]]);
        var id = sheet.AddChart("A1:C3", "Column", "E2");

        var listed = System.Text.Json.Nodes.JsonNode.Parse(objects.List())!.AsArray().Single()!;
        Assert.Equal("Column", listed["ChartType"]!.GetValue<string>());
        Assert.Equal(2, listed["SeriesCount"]!.GetValue<int>());

        Assert.True(objects.SetChartType(id, "pie"));
        Assert.True(objects.SetChartTitle(id, "Sales"));
        var described = System.Text.Json.Nodes.JsonNode.Parse(objects.Describe(id))!;
        Assert.Equal("Pie", described["Content"]!["Type"]!.GetValue<string>());
        Assert.Equal("Sales", described["Content"]!["ChartTitle"]!.GetValue<string>());

        _history.Undo();
        _history.Undo();
        Assert.Equal(PulseOffice.Charts.ChartType.Column, ((PulseOffice.Charts.ChartDefinition)Sheet.Objects.Single().Content).Type);
        Assert.True(objects.Remove(id));
        Assert.Empty(Sheet.Objects);
        _history.Undo();
        Assert.Single(Sheet.Objects);
        Assert.ThrowsAny<ArgumentException>(() => objects.SetShapeText(id, "x"));
    }

    [Fact]
    public void Agent_comment_threads_are_read_replied_and_removed_in_undoable_steps()
    {
        var comments = Create<CommentsFacade>();
        Assert.True(comments.Add("B2", "first"));
        Assert.True(comments.Reply("B2", "second"));
        Assert.True(comments.Resolve("B2", true));

        var thread = System.Text.Json.Nodes.JsonNode.Parse(comments.Thread("B2"))!;
        Assert.Equal("second", thread["Replies"]![0]!["Text"]!.GetValue<string>());
        Assert.True(thread["IsResolved"]!.GetValue<bool>());
        Assert.Equal("null", comments.Thread("C3"));

        Assert.Equal(1, comments.RemoveAll());
        Assert.Equal(0, comments.Count);
        _history.Undo();
        Assert.Equal(1, comments.Count);
        Assert.ThrowsAny<ArgumentException>(() => comments.Reply("C3", "nothing to reply to"));
    }

    [Fact]
    public void Agent_workbook_reader_hides_password_hashes_and_book_edits_undo()
    {
        var book = Create<BookFacade>();
        _workbook.Protection = new WorkbookProtection { Structure = false, PasswordHash = "secret-hash" };
        Sheet.Protection = new SheetProtection { IsEnabled = false, PasswordHash = "other-hash" };

        var described = book.Describe();
        Assert.DoesNotContain("secret-hash", described, StringComparison.Ordinal);
        Assert.Contains("DateEpoch", described, StringComparison.Ordinal);
        Assert.DoesNotContain("other-hash", Create<CellsFacade>().Sheet(), StringComparison.Ordinal);

        Assert.Throws<InvalidOperationException>(() => book.SetSheetHidden(Sheet.Name, true));
        Assert.True(book.DefineTable("Sales", "A1:C4"));
        Assert.Equal(1, _workbook.DatabaseRanges.Count);
        Assert.True(book.RemoveTable("Sales"));
        Assert.Equal(0, _workbook.DatabaseRanges.Count);
        _history.Undo();
        Assert.Equal(1, _workbook.DatabaseRanges.Count);
        Assert.True(book.SetTabColor(Sheet.Name, "#ff0000"));
        Assert.Equal("#FF0000", Sheet.TabColorHex);
    }

    [Fact]
    public void Agent_conditional_formats_and_validations_are_listed_by_index_and_removed()
    {
        var rules = Create<FormatRuleFacade>();
        var validation = Create<ValidationFacade>();
        rules.AddDataBar("A1:A5", "#2563EB", "#DC2626", true);
        validation.AddWholeNumber("B1:B5", 1, 10, "stop");

        var listed = System.Text.Json.Nodes.JsonNode.Parse(rules.List())!.AsArray();
        Assert.Equal(1, listed.Single()!["Index"]!.GetValue<int>());
        Assert.Contains("B1:B5", validation.List(), StringComparison.Ordinal);

        Assert.True(rules.Remove(1));
        Assert.Empty(Sheet.ConditionalRules);
        _history.Undo();
        Assert.Single(Sheet.ConditionalRules);
        Assert.Throws<ArgumentOutOfRangeException>(() => validation.Remove(2));
        Assert.True(validation.Remove(1));
        Assert.Empty(Sheet.Validations);
    }

    private sealed class DirectDispatcher : IScriptDispatcher
    {
        public T Read<T>(Func<T> read) => read();

        public void Change(Action change) => change();

        public void Show(Action show) => show();

        public T Write<T>(Func<T> write) => write();
    }

    private sealed class UnusedRasterImageFiles : PulseOffice.UI.Controls.Objects.IRasterImageFiles
    {
        public (int Width, int Height)? PixelSize(byte[] bytes) => null;
        public IReadOnlyList<string> ReadableExtensions => [];


        public string MediaTypeOf(string fileName) => "image/png";

        public Task<PulseOffice.UI.Controls.Objects.RasterSource?> PickAsync(CancellationToken ct) => Task.FromResult<PulseOffice.UI.Controls.Objects.RasterSource?>(null);

        public Task<string?> SaveAsync(PulseOffice.Drawing.Assets.RasterImageObject raster, string suggestedName, CancellationToken ct) => Task.FromResult<string?>(null);

        public PulseOffice.Drawing.Assets.RasterImageObject Replace(PulseOffice.Drawing.Assets.RasterImageObject raster, PulseOffice.UI.Controls.Objects.RasterSource source) => raster;

        public PulseOffice.UI.Controls.Objects.CompressionResult Compress(PulseOffice.Drawing.Assets.RasterImageObject raster, int maximumEdge, int jpegQuality, bool discardCrop = false) => throw new NotSupportedException();

        public Task<PulseOffice.UI.Controls.Objects.CompressionResult?> CompressAsync(PulseOffice.Drawing.Assets.RasterImageObject raster, CancellationToken ct) => Task.FromResult<PulseOffice.UI.Controls.Objects.CompressionResult?>(null);
    }

    private sealed class NullOutput : IScriptOutput
    {
        public void Write(string message) { }

        public IDisposable Capture(Action<string> sink) => new Released();
    }

    private sealed class Released : IDisposable
    {
        public void Dispose() { }
    }
}
