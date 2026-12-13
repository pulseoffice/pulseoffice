using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Desktop.Composition;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.UI.Dialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LedgerVisualPassV13Tests(HeadlessDesktopSession headless)
{
    private static readonly string[] ObjectCommands =
    [
        "ledger.chart.edit", "ledger.object.delete", "ledger.object.toFront", "ledger.object.alignLeft", "ledger.image.crop",
        "ledger.image.filterSepia", "ledger.object.hyperlink", "ledger.clipboard.copy",
    ];

    private readonly DesignTokens.Metrics _metrics = DesignTokens.For(InterfaceDensity.Compact);

    [Fact]
    public void Object_commands_have_their_own_menu()
    {
        var layout = PulseContextLayout.Build();
        foreach (var id in ObjectCommands) Assert.Contains(layout.PathsFor(id), path => path.StartsWith(SheetGridView.ObjectMenu + "/", StringComparison.Ordinal));
        foreach (var id in new[] { "ledger.sheet.insertRowsAbove", "data.connections", "ledger.format.cells", "ledger.clipboard.pasteValues" })
            Assert.DoesNotContain(layout.PathsFor(id), path => path.StartsWith(SheetGridView.ObjectMenu, StringComparison.Ordinal));
        Assert.Equal($"{SheetGridView.ObjectMenu}/image/filter", layout.PathFor("ledger.image.filterSepia"));
    }

    [Fact]
    public Task A_right_click_on_an_object_leaves_the_cell_cursor_and_asks_for_its_menu() => headless.Session.Dispatch(() =>
    {
        var provider = new ServiceCollection().AddSheetsEngine().BuildServiceProvider();
        var workbook = Workbook.CreateDefault();
        var placed = new PlacedObject { Id = "s", Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }, Anchor = new CellAddress(2, 2), Size = new DocumentSize(Twip.FromPoints(120), Twip.FromPoints(80)) };
        workbook.Sheets[0].Objects.Add(placed);
        var selection = new SheetSelection();
        var presenter = new PulseOffice.Sheets.Formatting.CellPresenter(new PulseOffice.Sheets.Formatting.NumberFormatter(
            System.Globalization.CultureInfo.InvariantCulture, serial => new DateTime(1899, 12, 30).AddDays(serial)));
        var grid = new SheetGridView(provider.GetRequiredService<ICalculationEngineFactory>().Create(workbook), presenter,
            new ConditionalFormattingEvaluator(provider.GetRequiredService<Evaluator>()), selection);
        var menus = new List<string>();
        grid.ContextMenuRequested += (_, root) => menus.Add(root);
        var window = new Window { Width = 800, Height = 500, Content = grid };
        window.Show();
        try
        {
            window.UpdateLayout();
            window.MouseDown(grid.ScreenBoundsOf(placed).Center, MouseButton.Right);
            window.MouseUp(grid.ScreenBoundsOf(placed).Center, MouseButton.Right);

            Assert.Equal([SheetGridView.ObjectMenu], menus);
            Assert.Equal(new CellAddress(0, 0), selection.Active);
            Assert.Same(placed, grid.SelectedObject);

            window.MouseDown(new Point(600, 400), MouseButton.Right);

            Assert.Equal([SheetGridView.ObjectMenu, SheetGridView.CellMenu], menus);
            Assert.NotEqual(new CellAddress(0, 0), selection.Active);
            Assert.Null(grid.SelectedObject);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_cell_editor_grows_with_its_text_and_wraps_at_the_edge() => headless.Session.Dispatch(() =>
    {
        var fit = new PulseOffice.Sheets.UI.LedgerViewParts.CellEditorFit();
        var editor = new TextBox { FontSize = 12, BorderThickness = new Thickness(2), Padding = new Thickness(2, 0), Text = "12" };
        var cell = new Rect(100, 40, 68, 20);

        Assert.Equal(new Size(68, 20), fit.Fit(editor, cell, new Size(600, 400), false).Size);

        editor.Text = "=SUM(C2:C9)*D4+SUM(E2:E9)";
        var grown = fit.Fit(editor, cell, new Size(600, 400), false);
        Assert.True(grown.Size.Width > 120);
        Assert.Equal(20, grown.Size.Height);
        Assert.False(grown.Wraps);

        var narrow = fit.Fit(editor, cell, new Size(200, 400), false);
        Assert.Equal(100, narrow.Size.Width);
        Assert.True(narrow.Wraps);
        Assert.True(narrow.Size.Height > 30);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Tiles_with_names_are_never_narrower_than_their_longest_word() => headless.Session.Dispatch(() =>
    {
        IconChoice[] choices = [new("a", "statistics.descriptive", "Beschreibende Statistik"), new("b", "statistics.anova", "Varianzanalyse"), new("c", "statistics.covariance", "Kovarianz")];
        var group = new IconChoiceGroup(choices, new IconCatalog(), _metrics, "x", showLabels: true, columns: 3);
        var window = new Window { Width = 800, Height = 300, Content = new Border { Width = 260, Child = group, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left } };
        window.Show();
        try
        {
            window.UpdateLayout();
            Assert.All(group.Items, item => Assert.True(item.Bounds.Width >= item.MinWidth - 0.5, $"{item.Bounds.Width} < {item.MinWidth}"));
            Assert.True(group.NaturalWidth > 260);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_single_filter_condition_hides_the_header_of_the_missing_join() => headless.Session.Dispatch(() =>
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var editor = new StandardFilterEditor(texts, _metrics, ["Nome", "Totale"]);
        var window = new Window { Width = 600, Height = 300, Content = editor };
        window.Show();
        try
        {
            window.UpdateLayout();
            var headers = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(editor).OfType<TextBlock>().ToList();
            Assert.False(headers.First(header => header.Text == texts["filter.join"]).IsVisible);
            var column = headers.First(header => header.Text == texts["filter.column"]);
            var field = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(editor).OfType<ComboBox>().First(box => box.IsVisible);
            Assert.Equal(field.TranslatePoint(default, window)!.Value.X, column.TranslatePoint(default, window)!.Value.X, 1.0);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_dialog_is_as_wide_as_its_footer() => headless.Session.Dispatch(() =>
    {
        var footer = new DialogFooter().WithCancel("Chiudi", () => { }).WithAction("Trova successivo", () => { }, primary: true)
            .WithAction("Sostituisci", () => { }).WithAction("Sostituisci tutto", () => { });
        var window = new Window { Width = 900, Height = 200, Content = new Border { Child = footer, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left } };
        window.Show();
        try
        {
            window.UpdateLayout();
            Assert.InRange(footer.NaturalWidth, footer.Bounds.Width - 1, footer.Bounds.Width + 40);
        }
        finally
        {
            window.Close();
        }
    }, TestContext.Current.CancellationToken);
}
