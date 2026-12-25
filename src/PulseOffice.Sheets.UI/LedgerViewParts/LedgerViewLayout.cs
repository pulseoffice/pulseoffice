using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerViewLayout(PulseOffice.Localization.ITextCatalog texts, PulseOffice.UI.Icons.IIconCatalog icons)
{
    private const int ExpandedLines = 4;

    private Grid? _formulaBar;
    private TextBox? _formulaBox;
    private Button? _expander;
    private readonly List<(PulseOffice.UI.Controls.GlyphButton Button, string Key)> _tabButtons = [];

    private static double LineHeight(DesignTokens.Metrics metrics) => metrics.ControlHeight + 8;

    public Border? FormulaBand { get; private set; }

    public GridScrollBars? ScrollBars { get; private set; }

    public bool FormulaBarExpanded { get; private set; }

    public event Action<bool>? ExpansionChosen;

    public void SetFormulaBarExpanded(bool expanded)
    {
        if (_formulaBar is null || _formulaBox is null || _expander is null) return;
        FormulaBarExpanded = expanded;
        _formulaBar.Sized(Grid.HeightProperty, m => expanded ? LineHeight(m) + (ExpandedLines - 1) * m.FontSize * 1.4 : LineHeight(m));
        _formulaBox.TextWrapping = expanded ? TextWrapping.Wrap : TextWrapping.NoWrap;
        _formulaBox.VerticalContentAlignment = expanded ? VerticalAlignment.Top : VerticalAlignment.Center;
        _expander.RenderTransform = expanded ? new ScaleTransform(1, -1) : null;
        NameExpander();
    }

    public void NameExpander()
    {
        if (_expander is null) return;
        var key = FormulaBarExpanded ? "ledger.formulaBar.collapse" : "ledger.formulaBar.expand";
        ToolTip.SetTip(_expander, texts[key]);
        Avalonia.Automation.AutomationProperties.SetName(_expander, texts[key]);
    }

    public Control Build(TextBox nameBox, TextBox formulaBox, SheetTabStrip sheetTabs, SheetGridView grid, Canvas overlay)
    {
        var formulaBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"),
        };
        formulaBar.Sized(Grid.HeightProperty, LineHeight);

        var marker = new TextBlock
        {
            Text = "fx",
            FontStyle = FontStyle.Italic,
            VerticalAlignment = VerticalAlignment.Top,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize + 2)
            .Sized(TextBlock.HeightProperty, LineHeight)
            .Sized(TextBlock.LineHeightProperty, LineHeight)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        nameBox.Sized(TextBox.HeightProperty, LineHeight);
        nameBox.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(nameBox, 0);
        Grid.SetColumn(marker, 1);
        Grid.SetColumn(formulaBox, 2);

        formulaBar.Children.Add(nameBox);
        formulaBar.Children.Add(marker);
        formulaBar.Children.Add(formulaBox);

        var expander = new Button
        {
            Padding = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Content = icons.Find("ui.chevronDown") is { } chevron
                ? new PulseOffice.UI.Controls.IconView(chevron, m => m.IconSize - 2).Themed(PulseOffice.UI.Controls.IconView.ForegroundProperty, Palette.Keys.TextPrimary)
                : null,
        }
            .Sized(Button.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0))
            .Sized(Button.HeightProperty, LineHeight)
            .Sized(Button.WidthProperty, m => m.ControlHeight);
        ToolTip.SetPlacement(expander, PlacementMode.BottomEdgeAlignedRight);
        expander.Classes.Add("dialogQuiet");
        expander.Click += (_, _) =>
        {
            SetFormulaBarExpanded(!FormulaBarExpanded);
            ExpansionChosen?.Invoke(FormulaBarExpanded);
        };
        Grid.SetColumn(expander, 3);
        formulaBar.Children.Add(expander);
        _formulaBar = formulaBar;
        _formulaBox = formulaBox;
        _expander = expander;
        SetFormulaBarExpanded(false);

        var formulaBand = new Border
        {
            Child = formulaBar,
            BorderThickness = new Thickness(0, 0, 0, 1),
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        FormulaBand = formulaBand;

        var layout = new DockPanel { LastChildFill = true };

        DockPanel.SetDock(formulaBand, Dock.Top);
        layout.Children.Add(formulaBand);

        var sheetBand = new Border
        {
            Child = TabBand(sheetTabs),
            BorderThickness = new Thickness(0, 1, 0, 0),
        }
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        DockPanel.SetDock(sheetBand, Dock.Bottom);
        layout.Children.Add(sheetBand);

        var surface = new Panel().KeepsLeftToRight();
        surface.Children.Add(grid);
        surface.Children.Add(overlay);

        ScrollBars = new GridScrollBars(grid, surface, texts);
        ScrollBars.Host.KeepsLeftToRight();
        layout.Children.Add(ScrollBars.Host);
        return layout;
    }

    private Grid TabBand(SheetTabStrip sheetTabs)
    {
        var band = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,*") }.KeepsLeftToRight();
        var previous = ScrollButton(PulseOffice.UI.Icons.InterfaceGlyphs.ArrowLeft, "sheet.tabs.previousSheet", () => sheetTabs.StepSheet(-1));
        var back = ScrollButton(PulseOffice.UI.Icons.InterfaceGlyphs.ChevronLeft, "sheet.tabs.scrollBack", () => sheetTabs.ScrollTabs(-1));
        var forward = ScrollButton(PulseOffice.UI.Icons.InterfaceGlyphs.ChevronRight, "sheet.tabs.scrollForward", () => sheetTabs.ScrollTabs(1));
        var next = ScrollButton(PulseOffice.UI.Icons.InterfaceGlyphs.ArrowRight, "sheet.tabs.nextSheet", () => sheetTabs.StepSheet(1));
        Grid.SetColumn(back, 1);
        Grid.SetColumn(forward, 2);
        Grid.SetColumn(next, 3);
        Grid.SetColumn(sheetTabs, 4);
        band.Children.Add(previous);
        band.Children.Add(back);
        band.Children.Add(forward);
        band.Children.Add(next);
        band.Children.Add(sheetTabs);
        return band;
    }

    private Button ScrollButton(PulseOffice.UI.Icons.IconGeometry glyph, string key, Action scroll)
    {
        var button = new PulseOffice.UI.Controls.GlyphButton(glyph, texts[key], scroll) { VerticalAlignment = VerticalAlignment.Bottom, Focusable = false };
        _tabButtons.Add((button, key));
        return button;
    }

    public void FollowLanguage()
    {
        NameExpander();
        foreach (var (button, key) in _tabButtons) button.Rename(texts[key]);
    }
}
