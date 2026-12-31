using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using PulseOffice.Document.Pages;
using PulseOffice.Foundation.Pages;
using PulseOffice.Localization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.CellFormat;
using PulseOffice.Sheets.UI.Conditional;
using PulseOffice.Sheets.UI.PageLayout;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LedgerFormatSurfacesTests(HeadlessDesktopSession headless)
{
    private readonly ITextCatalog _texts = new TextCatalog(UiLanguage.Italian);

    private static FormatCellsServices Services() => new(
        new NumberFormatDesigner(), new NumberFormatParser(),
        new NumberFormatter(CultureInfo.GetCultureInfo("it-IT"), serial => new DateTime(1899, 12, 30).AddDays(serial)),
        new MeasureUnits(), new IconCatalog(), new AngleDialGeometry(),
        new PulseOffice.UI.Controls.TextFormat.CharacterFormatTabs(null!, new PulseOffice.UI.Controls.Text.LanguageChoices(new TextCatalog(UiLanguage.Italian), new InterfaceLanguageNames(new TextCatalog(UiLanguage.Italian))), new PulseOffice.UI.Icons.TextFormatIcons(), null!, new PulseOffice.UI.Controls.TextFormat.CharacterSampleLayout(), new TextCatalog(UiLanguage.Italian)),
        new CellCharacterFormat(), new LocalFormatCode(new FixedSpreadsheetLocale(CultureInfo.GetCultureInfo("it-IT")), new FormatCodeVocabulary()), new PulseOffice.UI.Controls.TextFormat.CharacterSampleLayout());

    [Fact]
    public void Il_carattere_condiviso_rilegge_il_carattere_della_cella_senza_perdite()
    {
        var mapper = new CellCharacterFormat();
        var font = new CellFont { Family = "Georgia", Size = 13, Bold = true, DoubleUnderline = true, Underline = true, Overline = true, Shadow = true, Script = CellScript.Superscript, ColorHex = "#2563EB" };
        var request = mapper.Request(font, "Prova");

        Assert.Equal(font, mapper.Apply(CellFont.Default, request.Current));
        Assert.False(request.Offers(PulseOffice.UI.Controls.TextFormat.CharacterFeatures.Highlight));
    }

    private sealed class NoReferences : IReferenceSource
    {
        public PulseOffice.UI.Controls.References.IReferencePicker? Picker => null;

        public bool IsValid(string text) => true;
    }

    [Fact]
    public Task I_numeri_mostrano_il_valore_della_cella_nel_formato_scelto() => headless.Session.Dispatch(() =>
    {
        var page = new NumberFormatPage("General", new NumberFormatCatalog(), CellValue.Number(-1234.5), "B3", Services(), _texts);
        page.Choose(new NumberFormatChoice { Category = NumberCategory.Number, Decimals = 1, Thousands = true, Negative = NegativeNumberStyle.Parentheses });
        Assert.Equal("#,##0.0;(#,##0.0)", page.Code);
        Assert.Equal("(1.234,5)", page.SampleText);
        page.Choose(new NumberFormatChoice { Category = NumberCategory.Percent, Decimals = 0 });
        Assert.Equal("0%", page.Code);
        Assert.Equal((int)NumberCategory.Percent, page.Categories.SelectedIndex);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_allineamento_aggiorna_stile_e_anteprima() => headless.Session.Dispatch(() =>
    {
        var page = new CellAlignmentPage(CellStyle.Default, "Testo", Services(), _texts);
        page.Horizontal.SelectedIndex = (int)CellHorizontalAlignment.Right;
        page.Rotation.Dial.Step(45);
        Assert.Equal(45, page.Style.RotationDegrees);
        Assert.Equal(45, page.Preview.Shown.RotationDegrees);
        Assert.Equal(45, page.Rotation.Field.Value);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_intestazione_si_scrive_con_i_pulsanti_e_si_vede_in_anteprima() => headless.Session.Dispatch(() =>
    {
        var paper = new PaperCatalog().Default;
        var input = new SheetPageSetupInput(new PageSetup { Paper = paper }, [paper], string.Empty, string.Empty, string.Empty, "Vendite", "conti.ods", new NoReferences());
        var view = new SheetPageSetupView(input, new SheetPageSetupServices(new PageSketchLayout(), new HeaderFooterTokens(), new MeasureUnits(), new IconCatalog()), _texts);
        view.Build();
        var header = view.HeaderEditor!;
        header.Target(2);
        header.Insert(view.HeaderFields.First(field => field.Code == "&A"));
        header.Zones[1].Text = "Pagina [Pagina] di [Pagine]";
        var result = view.Collect();
        Assert.Equal("&A", result.Setup.Header.Right);
        Assert.Equal("Pagina &P di &N", result.Setup.Header.Center);
        Assert.Equal("Vendite", view.Sketch().Header!.Right);
        Assert.Equal("Pagina 1 di 3", view.Sketch().Header!.Center);
        Assert.Equal(4, view.Previews.Count);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Le_varianti_di_prima_pagina_e_pari_e_il_primo_numero_restano_nel_risultato() => headless.Session.Dispatch(() =>
    {
        var paper = new PaperCatalog().Default;
        var setup = new PageSetup
        {
            Paper = paper,
            DifferentFirstPage = true,
            DifferentOddEven = true,
            FirstHeader = new HeaderFooter(Center: "Copertina"),
            EvenFooter = new HeaderFooter(Left: "&P"),
            FirstPageNumber = 3,
        };
        var input = new SheetPageSetupInput(setup, [paper], string.Empty, string.Empty, string.Empty, "Vendite", "conti.ods", new NoReferences());
        var view = new SheetPageSetupView(input, new SheetPageSetupServices(new PageSketchLayout(), new HeaderFooterTokens(), new MeasureUnits(), new IconCatalog()), _texts);
        view.Build();
        view.FirstHeaderEditor!.Zones[0].Text = "Indice";
        var result = view.Collect().Setup;
        Assert.Equal("Indice", result.FirstHeader.Left);
        Assert.Equal("Copertina", result.FirstHeader.Center);
        Assert.Equal("&P", result.EvenFooter.Left);
        Assert.True(result.DifferentFirstPage);
        Assert.True(result.DifferentOddEven);
        Assert.Equal(3, result.FirstPageNumber);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class MemoryStore(params ConditionalRule[] rules) : IConditionalRuleStore
    {
        public List<ConditionalRule> Current { get; private set; } = [.. rules];

        public List<string> Steps { get; } = [];

        public PulseOffice.Sheets.Worksheet? Sheet => null;

        public IReadOnlyList<ConditionalRule> Rules() => Current;

        public bool Replace(IReadOnlyList<ConditionalRule> after, string title)
        {
            Current = [.. after];
            Steps.Add(title);
            return true;
        }
    }

    private sealed class FixedEditing(MemoryStore store, ConditionalRule? answer) : IConditionalRuleEditing
    {
        public Task<bool> EditAsync(ConditionalRule rule, int position, CancellationToken ct)
        {
            if (answer is null) return Task.FromResult(false);
            store.Replace(position < 0 ? [answer, .. store.Current] : [.. store.Current.Select((known, index) => index == position ? answer : known)], "edit");
            return Task.FromResult(true);
        }
    }

    private sealed class PendingEditing : IConditionalRuleEditing
    {
        public int Calls { get; private set; }

        public TaskCompletionSource<bool> Answer { get; } = new();

        public Task<bool> EditAsync(ConditionalRule rule, int position, CancellationToken ct)
        {
            Calls++;
            return Answer.Task;
        }
    }

    [Fact]
    public Task Invio_sul_pannello_delle_regole_e_gestito_subito_e_non_apre_due_editor() => headless.Session.Dispatch(() =>
    {
        var range = CellRange.Single(CellAddress.First);
        var rule = new ConditionalRuleCatalog().Default(ConditionalRuleKind.DataBar, range);
        var editing = new PendingEditing();
        var view = new ConditionalRulesPanel(new MemoryStore(rule), () => [range], editing, EditorServices(), _texts, canonical => canonical);
        view.List.SelectedIndex = 0;

        var first = new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter };
        view.List.RaiseEvent(first);
        var second = new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter };
        view.List.RaiseEvent(second);

        Assert.True(first.Handled);
        Assert.True(second.Handled);
        Assert.Equal(1, editing.Calls);
        editing.Answer.SetResult(false);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task The_selection_scope_follows_a_selection_change_without_a_history_step() => headless.Session.Dispatch(() =>
    {
        var range = CellRange.Single(CellAddress.First);
        var rule = new ConditionalRuleCatalog().Default(ConditionalRuleKind.DataBar, range);
        var view = new ConditionalRulesPanel(new MemoryStore(rule), () => [range], new PendingEditing(), EditorServices(), _texts, canonical => canonical);
        Assert.Equal(0, view.Scope.SelectedIndex);
        Assert.Single((System.Collections.IEnumerable)view.List.ItemsSource!);

        range = CellRange.Single(new CellAddress(4, 2));
        view.FollowSelection();

        Assert.Empty((System.Collections.IEnumerable)view.List.ItemsSource!);
        Assert.Equal(_texts.Format("conditional.scope.selection", range.ToString()), Avalonia.Automation.AutomationProperties.GetName(view.Scope.Items[0]));
        return Task.CompletedTask;
    }, CancellationToken.None);

    private ConditionalEditorServices EditorServices() => new(
        new ConditionalRuleCatalog(), new ConditionalPainting(new PulseOffice.Drawing.ConditionalIcons.ConditionalIconCatalog(), new IconPainter()),
        new GalleryNavigator(), new MeasureUnits(), new IconCatalog());

    [Fact]
    public Task Il_pannello_ordina_duplica_ed_elimina_le_regole_un_passo_alla_volta() => headless.Session.Dispatch(async () =>
    {
        var range = CellRange.Single(CellAddress.First);
        var catalog = new ConditionalRuleCatalog();
        var first = catalog.Default(ConditionalRuleKind.DataBar, range) with { Priority = 0 };
        var second = catalog.Default(ConditionalRuleKind.ColorScale, range) with { Priority = 1 };
        var created = catalog.Default(ConditionalRuleKind.IconSet, range);
        var store = new MemoryStore(first, second);
        var view = new ConditionalRulesPanel(store, () => [range], new FixedEditing(store, created), EditorServices(), _texts, canonical => canonical);
        Assert.Equal(2, view.List.ItemCount);

        view.MoveVisible(1, 0);
        Assert.Same(second, store.Current[0]);
        await view.Act(ConditionalRulesPanel.ActionNew);
        Assert.Same(created, store.Current[0]);
        view.List.SelectedIndex = 0;
        await view.Act(ConditionalRulesPanel.ActionDelete);
        view.List.SelectedIndex = 0;
        await view.Act(ConditionalRulesPanel.ActionDown);
        Assert.Equal([first.Visual, second.Visual], store.Current.Select(rule => rule.Visual));
        Assert.Equal(4, store.Steps.Count);
    }, CancellationToken.None);

    [Fact]
    public Task Il_pannello_sposta_nella_selezione_senza_scavalcare_le_regole_nascoste_e_duplica_sotto() => headless.Session.Dispatch(async () =>
    {
        var range = CellRange.Single(CellAddress.First);
        var elsewhere = CellRange.Single(new CellAddress(9, 9));
        var catalog = new ConditionalRuleCatalog();
        var shown = catalog.Default(ConditionalRuleKind.DataBar, range);
        var hidden = catalog.Default(ConditionalRuleKind.ColorScale, elsewhere);
        var moved = catalog.Default(ConditionalRuleKind.IconSet, range);
        var store = new MemoryStore(shown, hidden, moved);
        var view = new ConditionalRulesPanel(store, () => [range], new FixedEditing(store, null), EditorServices(), _texts, canonical => canonical);
        view.Scope.SelectedIndex = 0;
        Assert.Equal(2, view.List.ItemCount);

        view.List.SelectedIndex = 1;
        await view.Act(ConditionalRulesPanel.ActionUp);
        Assert.Equal([moved.Visual, shown.Visual, hidden.Visual], store.Current.Select(rule => rule.Visual));

        view.List.SelectedIndex = 0;
        await view.Act(ConditionalRulesPanel.ActionDuplicate);
        Assert.Equal([moved.Visual, moved.Visual, shown.Visual, hidden.Visual], store.Current.Select(rule => rule.Visual));
        Assert.Equal(1, view.List.SelectedIndex);
    }, CancellationToken.None);

    [Fact]
    public Task Il_pannello_attiva_interrompi_se_vera_come_un_passo() => headless.Session.Dispatch(() =>
    {
        var range = CellRange.Single(CellAddress.First);
        var rule = new ConditionalRuleCatalog().Default(ConditionalRuleKind.CellValue, range);
        var store = new MemoryStore(rule);
        var view = new ConditionalRulesPanel(store, () => [range], new FixedEditing(store, null), EditorServices(), _texts, canonical => canonical);

        view.ToggleStop(0);

        Assert.True(store.Current[0].StopIfTrue);
        Assert.Single(store.Steps);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_editor_delle_barre_imposta_asse_e_direzione() => headless.Session.Dispatch(() =>
    {
        var catalog = new ConditionalRuleCatalog();
        var view = new ConditionalRuleEditorView(catalog.Default(ConditionalRuleKind.DataBar, CellRange.Single(CellAddress.First)), string.Empty,
            new NoReferences(), EditorServices(), _texts);
        var boxes = view.GetLogicalDescendants().OfType<ComboBox>().ToList();
        boxes.Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == _texts["conditional.bar.axis"]).SelectedIndex = 1;
        boxes.Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == _texts["conditional.bar.direction"]).SelectedIndex = 2;

        Assert.Equal(DataBarAxis.Middle, view.Rule.Bar.Axis);
        Assert.Equal(DataBarDirection.RightToLeft, view.Rule.Bar.Direction);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_editor_delle_icone_imposta_soglie_e_icone_per_posizione() => headless.Session.Dispatch(() =>
    {
        var catalog = new ConditionalRuleCatalog();
        var view = new ConditionalRuleEditorView(catalog.Default(ConditionalRuleKind.IconSet, CellRange.Single(CellAddress.First)), string.Empty,
            new NoReferences(), EditorServices(), _texts);
        var count = view.Rule.IconCount;
        var values = view.GetLogicalDescendants().OfType<TextBox>().Where(box => Avalonia.Automation.AutomationProperties.GetName(box) == _texts["conditional.icons.value"]).ToList();
        Assert.Equal(count - 1, values.Count);
        values[0].Text = "80";
        Assert.Equal(count, view.Rule.Thresholds.Count);
        Assert.Equal(80, view.Rule.Thresholds[^1].Value);

        var icon = view.GetLogicalDescendants().OfType<ConditionalIconPicker>().First(picker => Avalonia.Automation.AutomationProperties.GetName(picker) == _texts.Format("conditional.icons.icon", 1));
        Assert.True(icon.Gallery.Items.Select(item => item.Group).Distinct().Count() > 2);
        icon.Gallery.Select(0);
        icon.Gallery.Invoke();
        Assert.Equal(count, view.Rule.CustomIcons.Count);
        Assert.True(view.Rule.CustomIcons[^1].IsNone);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Primi_e_ultimi_in_percentuale_si_fermano_a_cento() => headless.Session.Dispatch(() =>
    {
        var rule = new ConditionalRuleCatalog().Default(ConditionalRuleKind.TopBottom, CellRange.Single(CellAddress.First)) with { Operands = ["500"] };
        var view = new ConditionalRuleEditorView(rule, string.Empty, new NoReferences(), EditorServices(), _texts);
        Assert.Equal("500", view.Draft.TypedOperands[0]);
        var op = view.GetLogicalDescendants().OfType<ComboBox>().Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == _texts["condition.operator"]);
        op.SelectedIndex = 2;

        Assert.Equal(ConditionOperator.TopPercent, view.Rule.Operator);
        Assert.Equal("100", view.Draft.TypedOperands[0]);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_editor_cambia_tipo_e_l_anteprima_lo_segue() => headless.Session.Dispatch(() =>
    {
        var catalog = new ConditionalRuleCatalog();
        var view = new ConditionalRuleEditorView(catalog.Default(ConditionalRuleKind.CellValue, CellRange.Single(CellAddress.First)), string.Empty,
            new NoReferences(), EditorServices(), _texts);
        view.SwitchKind(ConditionalRuleKind.ColorScale);
        Assert.Equal(PulseOffice.Sheets.Formatting.ConditionalVisual.ColorScale, view.Preview.Rule!.Visual);
        view.SwitchKind(ConditionalRuleKind.CellValue);
        Assert.Equal(ConditionalRuleKind.CellValue, catalog.KindOf(view.Rule));
        Assert.Equal(catalog.Kinds.Count, view.Kinds.Items.Count);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task L_editor_imposta_deviazioni_standard_e_interruzione() => headless.Session.Dispatch(() =>
    {
        var catalog = new ConditionalRuleCatalog();
        var view = new ConditionalRuleEditorView(catalog.Default(ConditionalRuleKind.Average, CellRange.Single(CellAddress.First)), string.Empty,
            new NoReferences(), EditorServices(), _texts);
        var controls = view.GetLogicalDescendants().ToList();
        var deviations = controls.OfType<ComboBox>().Single(box => Avalonia.Automation.AutomationProperties.GetName(box) == _texts["condition.deviations"]);
        var stop = controls.OfType<CheckBox>().Single(box => Equals(box.Content, _texts["condition.stopIfTrue"]));

        deviations.SelectedIndex = 2;
        stop.IsChecked = true;

        Assert.Equal(2, view.Rule.StandardDeviations);
        Assert.True(view.Rule.StopIfTrue);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task La_sparkline_legge_i_dati_veri_per_l_anteprima() => headless.Session.Dispatch(() =>
    {
        var sheet = new Worksheet("Dati");
        for (var column = 0; column < 4; column++) sheet.SetValue(new CellAddress(0, column), CellValue.Number(column * 2 + 1));
        var view = new SparklineDialogView(sheet, "A1:D1", new NoReferences(),
            text => CellRange.TryParseA1(text, out var range) ? new SparklineSource(range, null) : null,
            new SparklineDialogServices(new PulseOffice.Sheets.UI.SparklinePainter(), new SparklineData(), new GalleryNavigator()), _texts);
        var points = view.Points();
        Assert.Equal([1d, 3d, 5d, 7d], points.Values.Select(value => value ?? 0));
        Assert.Equal(3, view.Kinds.Items.Count);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Round350_A_new_sparkline_scales_each_line_by_itself_and_shows_the_kinds_before_any_range() => headless.Session.Dispatch(() =>
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        var view = new SparklineDialogView(sheet, string.Empty, new NoReferences(),
            text => CellRange.TryParseA1(text, out var range) ? new SparklineSource(range, null) : null,
            new SparklineDialogServices(new PulseOffice.Sheets.UI.SparklinePainter(), new SparklineData(), new GalleryNavigator()), _texts);

        Assert.Equal(SparklineAxisBound.Individual, view.Minimum.Bound);
        Assert.Equal(SparklineAxisBound.Individual, view.Maximum.Bound);
        Assert.True(view.Points().IsEmpty);
        Assert.False(view.ShownPoints().IsEmpty);
        return Task.CompletedTask;
    }, CancellationToken.None);

    [Fact]
    public Task Editing_a_sparkline_group_starts_from_its_options_and_returns_bounds_and_dates() => headless.Session.Dispatch(() =>
    {
        var workbook = Workbook.CreateDefault();
        var host = workbook.Sheets[0];
        var other = workbook.AddSheet("Altro");
        for (var column = 0; column < 3; column++) other.SetValue(new CellAddress(0, column), CellValue.Number(column + 10));
        var group = new SparklineGroup
        {
            Id = "g",
            Sparklines = [],
            Kind = SparklineKind.Column,
            MinimumAxis = SparklineAxisBound.Custom,
            ManualMinimum = 5,
            MaximumAxis = SparklineAxisBound.Group,
            RightToLeft = true,
        };
        var view = new SparklineDialogView(host, "Altro!A1:C1", new NoReferences(),
            text => text.StartsWith("Altro!", StringComparison.Ordinal) && CellRange.TryParseA1(text.AsSpan(6), out var range)
                ? new SparklineSource(range, "Altro")
                : null,
            new SparklineDialogServices(new PulseOffice.Sheets.UI.SparklinePainter(), new SparklineData(), new GalleryNavigator()), _texts,
            new SparklineDialogStart("E1", "Altro!A2:C2", group));

        Assert.Equal([10d, 11d, 12d], view.Points().Values.Select(value => value ?? 0));
        Assert.Equal(5, view.Points().Minimum);

        view.Maximum.Mode.SelectedIndex = 2;
        view.Maximum.ValueBox.Text = "20";
        var result = view.Result;

        Assert.Equal("E1", result.Destination);
        Assert.Equal("Altro!A2:C2", result.Dates);
        Assert.Equal(SparklineKind.Column, result.Kind);
        Assert.Equal(SparklineAxisBound.Custom, result.MinimumAxis);
        Assert.Equal(5, result.ManualMinimum);
        Assert.Equal(SparklineAxisBound.Custom, result.MaximumAxis);
        Assert.Equal(20, result.ManualMaximum);
        Assert.True(result.RightToLeft);
        Assert.False(result.SameScale);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
