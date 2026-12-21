using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class HistoryListSlotFactory : IRibbonSlotFactory
{
    public bool Accepts(RibbonItem item) => item.Control is HistoryListSpec;

    public RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context) =>
        new HistoryListSlot(item, form, context);
}

public sealed class HistoryListSlot : RibbonSlot
{
    private const int MaximumShown = 100;

    private Button? _main;
    private Button? _arrow;
    private Flyout? _flyout;
    private readonly List<Button> _rows = [];
    private TextBlock? _summary;

    public HistoryListSlot(RibbonItem item, RibbonForm form, RibbonBuildContext context)
        : base(item, form, context) => Initialise();

    private HistoryListSpec Spec => (HistoryListSpec)Item.Control!;

    public Button? MainButton => _main;

    public Button? ArrowButton => _arrow;

    public int Marked { get; private set; }

    public IReadOnlyList<Button> Rows => _rows;

    public Control List()
    {
        _rows.Clear();
        var steps = Spec.Steps();
        var list = new StackPanel { Spacing = 0 }.Sized(StackPanel.MinWidthProperty, m => m.Scaled(220));
        for (var index = 0; index < Math.Min(steps.Count, MaximumShown); index++)
        {
            var count = index + 1;
            var row = Context.Flat(new TextBlock
            {
                Text = steps[index],
                FontSize = Context.Metrics.FontSize,
                TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(320)));
            row.HorizontalAlignment = HorizontalAlignment.Stretch;
            row.HorizontalContentAlignment = HorizontalAlignment.Left;
            row.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
            row.PointerEntered += (_, _) => Mark(count);
            row.GotFocus += (_, _) => Mark(count);
            row.Click += (_, _) => Choose(count);
            _rows.Add(row);
            list.Children.Add(row);
        }

        _summary = new TextBlock
        {
            FontSize = Context.Metrics.FontSizeSmall,
            Margin = new Thickness(Context.Metrics.SpacingSmall, Context.Metrics.SpacingSmall, Context.Metrics.SpacingSmall, 2),
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Mark(_rows.Count == 0 ? 0 : 1);
        return new StackPanel
        {
            Children =
            {
                new ScrollViewer { Content = list, MaxHeight = 360, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled },
                _summary,
            },
        };
    }

    public void Mark(int count)
    {
        Marked = count;
        for (var index = 0; index < _rows.Count; index++) _rows[index].Classes.Set("checked", index < count);
        if (_summary is not null) _summary.Text = Context.Texts.Format(Spec.CountKey, count);
    }

    public void Choose(int count)
    {
        _flyout?.Hide();
        if (count > 0) Context.Invoke(Item.Command, count);
    }

    protected override Control Build()
    {
        _flyout = Context.Popover(List);
        _main = Context.Flat(Context.Icon(Item.Command.Id.Value));
        _main.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
        _main.CornerRadius = new CornerRadius(Context.Metrics.RadiusTight, 0, 0, Context.Metrics.RadiusTight);
        _main.Click += (_, _) => Context.Invoke(Item.Command);

        _arrow = Context.Flat(Context.Chevron(0.6), width: 14);
        _arrow.Padding = default;
        _arrow.CornerRadius = new CornerRadius(0, Context.Metrics.RadiusTight, Context.Metrics.RadiusTight, 0);
        _arrow.Click += (_, _) => Context.Dismissal.Toggle(_flyout!, _main);
        Opener = _arrow;

        return new StackPanel { Orientation = Orientation.Horizontal, Children = { _main, _arrow } };
    }

    protected override void Update()
    {
        if (_main is not null)
        {
            ToolTip.SetTip(_main, Context.Tooltip(Item));
            Avalonia.Automation.AutomationProperties.SetName(_main, Item.Title);
        }
        if (_arrow is null) return;
        ToolTip.SetTip(_arrow, Item.Title);
        Avalonia.Automation.AutomationProperties.SetName(_arrow, Item.Title);
        _arrow.IsEnabled = Spec.Steps().Count > 0;
    }
}
