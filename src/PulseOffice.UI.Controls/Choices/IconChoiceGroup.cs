using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Text;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Choices;

public sealed record IconChoice(string Key, string Icon, string Label);

public interface INaturalWidth
{
    double NaturalWidth { get; }
}

public sealed class IconChoiceGroup : UserControl, INaturalWidth
{
    static IconChoiceGroup() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<IconChoiceGroup>(null);

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.FieldAutomationPeer(this, namedByField: false);

    private const double FrameAllowance = 6;

    private readonly IReadOnlyList<IconChoice> _choices;
    private readonly ExclusiveChoices _group = new();
    private readonly ILabelWidth _widths;
    private readonly bool _sized;
    private readonly int _columns;

    public IconChoiceGroup(
        IReadOnlyList<IconChoice> choices, IIconCatalog? icons,
        string accessibleName, int selected = 0, bool showLabels = false, int columns = 0, ILabelWidth? widths = null)
    {
        _widths = widths ?? new LabelWidth(new ThemeInterfaceFont());
        ArgumentNullException.ThrowIfNull(choices);
        _choices = choices;
        _columns = showLabels ? columns : 0;
        _sized = showLabels && columns == 0;

        Panel row = columns > 0
            ? new FittingGridPanel { MaximumColumns = columns }
            : new SegmentPanel();
        foreach (var choice in choices)
        {
            var item = new ToggleButton
            {
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = columns > 0 || showLabels ? HorizontalAlignment.Left : HorizontalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = Face(choice, icons, showLabels, wraps: columns > 0 || showLabels),
            }.Sized(ToggleButton.MinWidthProperty, m => showLabels
                    ? Math.Ceiling(_widths.WidestWord(choice.Label, m.FontSize) + Chrome(m)) + 2
                    : m.ControlHeight + 4)
                .Sized(ToggleButton.HeightProperty, m => columns > 0 || showLabels ? double.NaN : m.ControlHeight)
                .Sized(ToggleButton.MinHeightProperty, m => m.ControlHeight)
                .Sized(ToggleButton.PaddingProperty, m => new Thickness(showLabels ? m.SpacingSmall : 0, showLabels ? 2 : 0))
                .Sized(ToggleButton.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
            item.Classes.Add("iconChoice");
            _group.Add(item, choice.Label);
            row.Children.Add(item);
        }

        _group.Select(Math.Clamp(selected, -1, choices.Count - 1), notify: false);
        _group.Changed += (_, index) => SelectionChanged?.Invoke(this, index);

        var frame = new Border
        {
            Padding = new Thickness(2),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = row,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight + 2)).Themed(Border.BorderBrushProperty, Palette.Keys.FieldBorder)
         .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);

        AutomationProperties.SetName(this, accessibleName);
        Content = frame;
    }

    public event EventHandler<int>? SelectionChanged;

    public double NaturalWidth =>
        _sized ? _choices.Sum(choice => Math.Ceiling(_widths.Of(choice.Label, Metrics.FontSize) + Chrome(Metrics)) + 2) + FrameAllowance
        : _columns > 0 ? Math.Min(_columns, _choices.Count) * (Items.Max(item => item.MinWidth) + SegmentPanel.Gap) + FrameAllowance
        : 0;

    private DesignTokens.Metrics Metrics => InterfaceMetrics.GetCurrent(this);

    private double Chrome(DesignTokens.Metrics metrics) => 3 * metrics.SpacingSmall + metrics.IconSize + SegmentPanel.Gap;

    public IReadOnlyList<ToggleButton> Items => _group.Items;

    public int SelectedIndex
    {
        get => _group.Selected;
        set => _group.Select(value, notify: true);
    }

    public string? SelectedKey => _group.Selected >= 0 ? _choices[_group.Selected].Key : null;

    public void Relabel(int index, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (index < 0 || index >= Items.Count) return;
        var item = Items[index];
        AutomationProperties.SetName(item, label);
        ToolTip.SetTip(item, label);
        if ((item.Content as TextBlock ?? (item.Content as Panel)?.Children.OfType<TextBlock>().FirstOrDefault()) is { } text) text.Text = label;
    }

    public void SelectKey(string key)
    {
        var index = _choices.ToList().FindIndex(choice => choice.Key == key);
        if (index >= 0) SelectedIndex = index;
    }

    private static Control Face(IconChoice choice, IIconCatalog? icons, bool showLabel, bool wraps)
    {
        Control? glyph = !string.IsNullOrEmpty(choice.Icon) && icons?.Find(choice.Icon) is { } geometry
            ? new IconView(geometry, m => m.IconSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary)
            : null;

        if (glyph is null || showLabel)
        {
            var label = new PulseOffice.UI.Controls.Text.SnugTextBlock
            {
                Text = choice.Label,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = wraps ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
            if (glyph is null) return label;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            var face = new DockPanel { Children = { glyph, label } };
            DockPanel.SetDock(glyph, Dock.Left);
            glyph.Sized(Control.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
            return face;
        }

        return glyph;
    }
}

public sealed record IconChoiceField(string Key, string Label, IReadOnlyList<IconChoice> Choices, IIconCatalog? Icons, int Initial = 0)
    : CustomFormField(Key, Label)
{
    public bool ShowLabels { get; init; }

    public int Columns { get; init; }

    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var group = new IconChoiceGroup(Choices, Icons, Label, Initial, ShowLabels, Columns);
        return new FormFieldEditor(group, () => Math.Max(group.SelectedIndex, 0)) { Observe = changed => group.SelectionChanged += (_, _) => changed() };
    }
}
