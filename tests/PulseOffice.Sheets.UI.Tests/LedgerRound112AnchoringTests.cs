using Avalonia.Controls;
using Avalonia.LogicalTree;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Pages;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.Sheets.UI.PageLayout;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class LedgerRound112AnchoringTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection()
            .AddSheetsEngine()
            .BuildServiceProvider()
            .GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    private readonly ITextCatalog _texts = new TextCatalog(UiLanguage.English);

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private sealed class AnsweringDialogs(Func<Control, object?> answer) : IDialogService
    {
        public bool IsDialogOpen => false;

        public List<Control> Shown { get; } = [];

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown.Add(content);
            return Task.FromResult((TResult?)answer(content));
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    private (Workbook Workbook, ActiveSheetContext Context, PulseOffice.Document.Commands.UndoStack History) Ledger(PlacedObject selected)
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Objects.Add(selected);
        var history = new PulseOffice.Document.Commands.UndoStack();
        var context = new ActiveSheetContext();
        PlacedObject? current = selected;
        context.Attach(new SheetTarget
        {
            Workbook = workbook,
            SheetIndex = 0,
            History = history,
            Engine = Engines.Create(workbook),
            Selection = () => new CellRange(new CellAddress(0, 0), new CellAddress(0, 0)),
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
            ReadSelectedObject = () => current,
            ReadSelectedObjects = () => current is null ? [] : [current],
            WriteSelectedObjects = _ => { },
            SelectSheet = _ => { },
            WriteSelectedObject = placed => current = placed,
        });
        return (workbook, context, history);
    }

    [Fact]
    public Task The_format_panel_sets_the_anchoring_and_undo_restores_it() => Session.Dispatch(() =>
    {
        var placed = new PlacedObject
        {
            Id = "s1",
            Content = new ShapeObject { Id = "s1", Shape = ShapeKind.Rectangle },
            Anchor = new CellAddress(1, 1),
            Size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1)),
        };
        var (workbook, context, history) = Ledger(placed);
        var target = (PulseOffice.UI.Controls.Formatting.IPlacedFormatTarget)new PulseOffice.Sheets.UI.ObjectFormatting.LedgerFormatSource(
            context, new PulseOffice.UI.Controls.Formatting.FormatEditRounds(), _texts, new PulseOffice.Sheets.UI.ShapeText.LedgerShapeFitting()).Current!;

        var choice = Assert.Single(target.Placement);
        Assert.Equal(1, choice.Selected);
        Assert.Equal("ledger.object.anchoring.fixed", choice.OptionKeys[^1]);
        target.ChoosePlacement("anchoring", 2);

        Assert.Equal(ObjectAnchoring.Fixed, workbook.Sheets[0].Objects[0].Anchoring);
        history.Undo();
        Assert.Equal(ObjectAnchoring.Move, workbook.Sheets[0].Objects[0].Anchoring);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_late_panel_commit_after_a_cell_click_does_not_reselect_the_object() => Session.Dispatch(() =>
    {
        var placed = new PlacedObject
        {
            Id = "s1",
            Content = new ShapeObject { Id = "s1", Shape = ShapeKind.Rectangle },
            Anchor = new CellAddress(1, 1),
            Size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1)),
        };
        var (workbook, context, _) = Ledger(placed);
        var labelled = (PulseOffice.UI.Controls.Formatting.ILabelledFormatTarget)new PulseOffice.Sheets.UI.ObjectFormatting.LedgerFormatSource(
            context, new PulseOffice.UI.Controls.Formatting.FormatEditRounds(), _texts, new PulseOffice.Sheets.UI.ShapeText.LedgerShapeFitting()).Current!;

        context.SelectObject(null);
        labelled.ChangeLabels("title", labelled.Labels with { Title = "Vendite" });

        Assert.Equal("Vendite", workbook.Sheets[0].Objects[0].Content.Title);
        Assert.Null(context.SelectedObject);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task On_a_protected_sheet_the_format_panel_edits_alt_text_but_not_geometry() => Session.Dispatch(() =>
    {
        var placed = new PlacedObject
        {
            Id = "s1",
            Content = new ShapeObject { Id = "s1", Shape = ShapeKind.Rectangle },
            Anchor = new CellAddress(1, 1),
            Size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1)),
        };
        var (workbook, context, _) = Ledger(placed);
        workbook.Sheets[0].Protection = new SheetProtection { IsEnabled = true };
        var target = new PulseOffice.Sheets.UI.ObjectFormatting.LedgerFormatSource(
            context, new PulseOffice.UI.Controls.Formatting.FormatEditRounds(), _texts, new PulseOffice.Sheets.UI.ShapeText.LedgerShapeFitting()).Current;

        Assert.True(Assert.IsAssignableFrom<PulseOffice.UI.Controls.Formatting.IProtectedFormatTarget>(target).Protected);
        var framed = (PulseOffice.UI.Controls.Formatting.IFramedFormatTarget)target!;
        framed.ChangeFrame("width", framed.Frame with { Width = 5 });
        var labelled = (PulseOffice.UI.Controls.Formatting.ILabelledFormatTarget)target!;
        labelled.ChangeLabels("title", labelled.Labels with { Title = "Logo" });

        Assert.Equal(Twip.FromCentimeters(2), workbook.Sheets[0].Objects[0].Size.Width);
        Assert.Equal("Logo", workbook.Sheets[0].Objects[0].Content.Title);
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task A_custom_paper_is_shown_as_custom_with_its_size() => Session.Dispatch(() =>
    {
        var papers = new PaperCatalog();
        var custom = new PaperSize("custom", new DocumentSize(Twip.FromMillimeters(123), Twip.FromMillimeters(234)));
        var input = new SheetPageSetupInput(new PageSetup { Paper = custom }, papers.All, string.Empty, string.Empty, string.Empty, "Sheet1", "book.ods", Fake<IReferenceSource>());
        var view = new SheetPageSetupView(input, new SheetPageSetupServices(new PageSketchLayout(), new HeaderFooterTokens(), new MeasureUnits(), new IconCatalog()), _texts);
        var root = view.Build();
        new Window { Content = root }.Show();

        var paper = root.GetLogicalDescendants().OfType<ComboBox>()
            .First(box => box.ItemsSource is IEnumerable<string> items && items.Any(item => item.Contains("A4", StringComparison.Ordinal)));
        var shown = ((IEnumerable<string>)paper.ItemsSource!).ElementAt(paper.SelectedIndex);
        Assert.StartsWith(_texts["page.paper.custom"], shown, StringComparison.Ordinal);
        Assert.Contains("123 × 234 mm", shown, StringComparison.Ordinal);
        Assert.Equal(custom, view.Collect().Setup.Paper);
    }, TestContext.Current.CancellationToken);
}
