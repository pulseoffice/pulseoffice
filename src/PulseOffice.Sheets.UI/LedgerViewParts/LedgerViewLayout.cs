using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerViewLayout(DesignTokens.Metrics metrics, PulseOffice.Localization.ITextCatalog texts, PulseOffice.UI.Icons.IIconCatalog icons)
{
    private const int ExpandedLines = 4;

    private Grid? _formulaBar;
    private TextBox? _formulaBox;
    private Button? _expander;

    private double LineHeight => metrics.ControlHeight + metrics.SpacingMedium;

    public Border? FormulaBand { get; private set; }

    public bool FormulaBarExpanded { get; private set; }

    public event Action<bool>? ExpansionChosen;

    public void SetFormulaBarExpanded(bool expanded)
    {
        if (_formulaBar is null || _formulaBox is null || _expander is null) return;
        FormulaBarExpanded = expanded;
        var single = LineHeight;
        _formulaBar.Height = expanded ? single + (ExpandedLines - 1) * metrics.FontSize * 1.4 : single;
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
            Height = LineHeight,
        };

        var marker = new TextBlock
        {
            Text = "fx",
            FontStyle = FontStyle.Italic,
            Margin = new Thickness(metrics.SpacingMedium, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Height = LineHeight,
            LineHeight = LineHeight,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        nameBox.Height = LineHeight;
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
            Margin = new Thickness(metrics.SpacingSmall, 0, 0, 0),
            MinHeight = 0,
            MinWidth = 0,
            Width = metrics.ControlHeight,
            Height = LineHeight,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
            Content = icons.Find("ui.chevronDown") is { } chevron
                ? new PulseOffice.UI.Controls.IconView(chevron, metrics.IconSize - 2).Themed(PulseOffice.UI.Controls.IconView.ForegroundProperty, Palette.Keys.TextPrimary)
                : null,
        };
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
            Padding = new Thickness(metrics.SpacingSmall, metrics.SpacingSmall),
            BorderThickness = new Thickness(0, 0, 0, 1),
        }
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

        var surface = new Panel();
        surface.Children.Add(grid);
        surface.Children.Add(overlay);

        layout.Children.Add(surface);
        return layout;
    }

    private Grid TabBand(SheetTabStrip sheetTabs)
    {
        var band = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,Auto,*") };
        var previous = ScrollButton("\u2190", "sheet.tabs.previousSheet", () => sheetTabs.StepSheet(-1));
        var back = ScrollButton("\u2039", "sheet.tabs.scrollBack", () => sheetTabs.ScrollTabs(-1));
        var forward = ScrollButton("\u203A", "sheet.tabs.scrollForward", () => sheetTabs.ScrollTabs(1));
        var next = ScrollButton("\u2192", "sheet.tabs.nextSheet", () => sheetTabs.StepSheet(1));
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

    private Button ScrollButton(string glyph, string key, Action scroll)
    {
        var button = new Button
        {
            Content = glyph,
            Padding = new Thickness(metrics.SpacingSmall, 0),
            MinHeight = 0,
            Height = metrics.ControlHeight,
            VerticalAlignment = VerticalAlignment.Bottom,
            Focusable = false,
        };
        button.Classes.Add("dialogQuiet");
        ToolTip.SetTip(button, texts[key]);
        Avalonia.Automation.AutomationProperties.SetName(button, texts[key]);
        button.Click += (_, _) => scroll();
        return button;
    }
}
