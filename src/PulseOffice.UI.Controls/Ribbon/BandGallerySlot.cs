using PulseOffice.UI.Controls.Choices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class BandGallerySlotFactory(IRibbonBandLayout layout, IColorContrast contrast) : IRibbonSlotFactory
{
    public bool Accepts(RibbonItem item) => item.Control is ChoiceSpec { FillsHeight: true };

    public RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context) => form switch
    {
        RibbonForm.Compact or RibbonForm.Condensed => new ChoiceSlot(item, form, context, contrast),
        RibbonForm.Popover => new BandGridSlot(item, form, context),
        _ => new BandGallerySlot(item, form, context, layout),
    };
}

public sealed class BandGridSlot : RibbonSlot
{
    private readonly ContentControl _host = new();

    public BandGridSlot(RibbonItem item, RibbonForm form, RibbonBuildContext context)
        : base(item, form, context) => Initialise();

    protected override Control Build() => _host;

    protected override void Update()
    {
        var spec = (ChoiceSpec)Item.Control!;
        _host.Content = new ChoiceGrid(Context).Build(spec, Item.Title,
            choice => Context.Invoke(Item.Command, choice.Key),
            spec.MoreCommandId is { } more ? () => Context.Invoke(more) : null);
    }
}

public sealed class BandGallerySlot : RibbonSlot, INarrowingSlot
{
    private const double ArrowWidth = 18;
    private const double CaptionHeight = 16;

    private readonly IRibbonBandLayout _layout;
    private RibbonBandPanel? _panel;
    private Button? _up;
    private Button? _down;
    private Flyout? _flyout;
    private string? _shownCurrent;
    private IReadOnlyList<RibbonChoice> _shownChoices = [];
    private bool _revealed;

    public BandGallerySlot(RibbonItem item, RibbonForm form, RibbonBuildContext context, IRibbonBandLayout layout)
        : base(item, form, context)
    {
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        Initialise();
    }

    private ChoiceSpec Spec => (ChoiceSpec)Item.Control!;

    protected override Control Build()
    {
        _flyout = Context.Popover(() => new ChoiceGrid(Context).Build(Spec, Item.Title, Choose,
            Spec.MoreCommandId is { } more ? () =>
            {
                _flyout?.Hide();
                Context.Invoke(more);
            } : null));

        _panel = new RibbonBandPanel(_layout, Spec.Band, Context.Metrics.SpacingSmall / 2 + 1)
        {
            Margin = new Thickness(3),
            Height = Context.ItemHeight * 3 - 8,
        };

        _up = Arrow("ui.chevronUp", Context.Texts["ribbon.gallery.previousRow"], () => Scroll(-1));
        _down = Arrow("ui.chevronDown", Context.Texts["ribbon.gallery.nextRow"], () => Scroll(1));
        var more = Arrow("ui.galleryMore", Item.Title, () => Context.Dismissal.Toggle(_flyout!, this));
        ToolTip.SetTip(more, Item.Title);

        var arrows = new Grid { RowDefinitions = new RowDefinitions("*,*,*") }.Sized(Grid.WidthProperty, m => m.Scaled(ArrowWidth));
        Grid.SetRow(_down, 1);
        Grid.SetRow(more, 2);
        arrows.Children.Add(_up);
        arrows.Children.Add(_down);
        arrows.Children.Add(more);

        var divider = new Border { Width = 1 }.Themed(Border.BackgroundProperty, Palette.Keys.Border);

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto") };
        Grid.SetColumn(divider, 1);
        Grid.SetColumn(arrows, 2);
        layout.Children.Add(_panel);
        layout.Children.Add(divider);
        layout.Children.Add(arrows);

        var box = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(Context.Metrics.Radius),
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(0, 1),
            Child = layout,
        };

        box.Themed(Border.BackgroundProperty, Palette.Keys.Surface);
        box.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        box.PointerWheelChanged += (_, e) =>
        {
            Scroll(e.Delta.Y > 0 ? -1 : 1);
            e.Handled = true;
        };

        return box;
    }

    public bool Narrow()
    {
        if (_panel?.Narrow() != true) return false;
        Settle();
        return true;
    }

    public bool WidenOne()
    {
        if (_panel?.WidenOne() != true) return false;
        Settle();
        return true;
    }

    public bool Stretch(double extra)
    {
        if (_panel?.Stretch(extra) != true) return false;
        Settle();
        return true;
    }

    public void Widen()
    {
        if (_panel?.Widen() == true) Settle();
    }

    private void Settle()
    {
        if (_panel is null) return;
        foreach (var around in _panel.GetVisualAncestors().TakeWhile(visual => visual is not RibbonGroupsPanel).OfType<Layoutable>()) around.InvalidateMeasure();
        _panel.FirstRow = _layout.Reveal(IndexOf(_shownChoices, _shownCurrent), _panel.FirstRow, _panel.Metrics(0));
        UpdateArrows();
    }

    private Button Arrow(string icon, string name, Action run)
    {
        var button = Context.Flat(Context.Icon(icon, Context.Metrics.IconSize * 0.6), width: ArrowWidth, height: double.NaN);
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        button.Padding = default;
        button.CornerRadius = default;
        button.VerticalAlignment = VerticalAlignment.Stretch;
        button.Click += (_, _) => run();
        return button;
    }

    private void Scroll(int delta)
    {
        if (_panel is null) return;
        _panel.FirstRow = _layout.Clamp(_panel.FirstRow + delta, _panel.Metrics(0));
        UpdateArrows();
    }

    private void UpdateArrows()
    {
        if (_panel is null || _up is null || _down is null) return;
        var metrics = _panel.Metrics(0);
        _up.IsEnabled = _panel.FirstRow > 0;
        _down.IsEnabled = _panel.FirstRow < metrics.LastFirstRow;
    }

    protected override void Update()
    {
        if (_panel is null) return;

        var choices = Spec.Choices();
        var current = Spec.Current();

        if (choices.SequenceEqual(_shownChoices))
        {
            for (var index = 0; index < choices.Count && index < _panel.Children.Count; index++)
                _panel.Children[index].MarkChosen(choices[index].Key == current);
        }
        else
        {
            _panel.Children.Clear();
            foreach (var choice in choices) _panel.Children.Add(Tile(choice, choice.Key == current));
            _shownChoices = choices;
        }

        var metrics = _panel.Metrics(0);
        _panel.FirstRow = !_revealed || current != _shownCurrent
            ? _layout.Reveal(IndexOf(choices, current), _panel.FirstRow, metrics)
            : _layout.Clamp(_panel.FirstRow, metrics);

        _revealed = true;
        _shownCurrent = current;
        UpdateArrows();
        ToolTip.SetTip(this, Context.Tooltip(Item));
    }

    private int IndexOf(IReadOnlyList<RibbonChoice> choices, string? current)
    {
        for (var index = 0; index < choices.Count; index++)
            if (choices[index].Key == current) return index;
        return -1;
    }

    private Button Tile(RibbonChoice choice, bool selected)
    {
        var metrics = _panel!.Metrics(_panel.Height);
        Control body = Picture(choice, metrics) ?? Caption(choice, TextWrapping.Wrap);

        body.HorizontalAlignment = HorizontalAlignment.Stretch;
        body.VerticalAlignment = VerticalAlignment.Stretch;

        var button = Context.Flat(body, width: metrics.TileWidth, height: metrics.TileHeight);
        button.Classes.Add("tile");
        button.Padding = new Thickness(2);
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        button.VerticalContentAlignment = VerticalAlignment.Stretch;
        button.MarkChosen(selected);
        button.Click += (_, _) => Choose(choice);
        ToolTip.SetTip(button, choice.Title);
        new RibbonChoiceHover(Spec.Hover).Attach(button, choice.Key);

        return button;
    }

    private Control? Picture(RibbonChoice choice, RibbonBandMetrics metrics)
    {
        var named = Spec.Band.Rows == 1;
        var height = Math.Max(1, metrics.TileHeight - 6 - (named ? CaptionHeight : 0));
        var width = named ? Math.Min(Math.Max(1, metrics.TileWidth - 6), height * Spec.Band.CurrentAspect) : Math.Max(1, metrics.TileWidth - 6);
        if (Context.Thumbnail(choice.Thumbnail, width, height) is not { } picture) return null;
        if (!named) return picture;

        picture.HorizontalAlignment = HorizontalAlignment.Center;
        var caption = Caption(choice, TextWrapping.NoWrap);
        caption.Height = CaptionHeight;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        return new StackPanel { Children = { picture, caption } };
    }

    private TextBlock Caption(RibbonChoice choice, TextWrapping wrapping) => new PulseOffice.UI.Controls.Text.SnugTextBlock
    {
        Text = choice.Title,
        FontSize = Context.Metrics.FontSizeSmall,
        TextWrapping = wrapping,
        TextAlignment = TextAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private void Choose(RibbonChoice choice)
    {
        _flyout?.Hide();
        Context.Invoke(Item.Command, choice.Key);
    }
}
