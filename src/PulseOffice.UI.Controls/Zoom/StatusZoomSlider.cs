using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Zoom;

public sealed class StatusZoomSlider : StackPanel
{
    private const double Step = 10;
    private const double Middle = 100;

    private readonly Slider _slider;
    private readonly ITextCatalog _texts;
    private readonly Button _out;
    private readonly Button _in;
    private double _minimum = 10;
    private double _maximum = 400;
    private bool _showing;

    public event EventHandler<double>? ZoomRequested;

    public StatusZoomSlider(ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _texts = texts;
        Orientation = Orientation.Horizontal;
        VerticalAlignment = VerticalAlignment.Center;
        Spacing = 2;
        IsVisible = false;

        _slider = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, -6),
        }.Sized(Slider.WidthProperty, m => m.Scaled(110));
        _slider.PropertyChanged += (_, args) =>
        {
            if (args.Property != Avalonia.Controls.Primitives.RangeBase.ValueProperty || _showing) return;
            ZoomRequested?.Invoke(this, Math.Round(PercentAt(_slider.Value)));
        };

        _out = StepButton(InterfaceGlyphs.Minus, -Step);
        _in = StepButton(InterfaceGlyphs.Plus, Step);
        Children.Add(_out);
        Children.Add(_slider);
        Children.Add(_in);
        Relabel();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _texts.LanguageChanged += OnLanguageChanged;
        Relabel();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _texts.LanguageChanged -= OnLanguageChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Relabel();

    private void Relabel()
    {
        Label(_slider, _texts["zoom.slider"]);
        Label(_out, _texts["zoom.out"]);
        Label(_in, _texts["zoom.in"]);
    }

    private static void Label(Control control, string name)
    {
        AutomationProperties.SetName(control, name);
        ToolTip.SetTip(control, name);
    }

    public double? Percent { get; private set; }

    public void Show(double? percent, double minimum, double maximum)
    {
        Percent = percent;
        IsVisible = percent is not null;
        if (percent is not { } value) return;
        _minimum = Math.Min(minimum, Middle);
        _maximum = Math.Max(maximum, Middle);
        _showing = true;
        _slider.Value = PositionOf(value);
        _showing = false;
    }

    public void StepBy(double delta)
    {
        if (Percent is not { } current) return;
        var next = Math.Clamp((Math.Floor(current / Step) * Step) + (delta > 0 ? Step : current % Step == 0 ? -Step : 0), _minimum, _maximum);
        ZoomRequested?.Invoke(this, next);
    }

    public double PositionOf(double percent) => percent <= Middle
        ? 0.5 * (Math.Clamp(percent, _minimum, Middle) - _minimum) / (Middle - _minimum)
        : 0.5 + 0.5 * (Math.Clamp(percent, Middle, _maximum) - Middle) / (_maximum - Middle);

    public double PercentAt(double position) => position <= 0.5
        ? _minimum + (Middle - _minimum) * position * 2
        : Middle + (_maximum - Middle) * (position - 0.5) * 2;

    private Button StepButton(IconGeometry glyph, double delta)
    {
        var button = new Button
        {
            Content = new IconView(glyph, m => m.IconSize - 4) { VerticalAlignment = VerticalAlignment.Center }
                .Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
            Padding = new Thickness(4, 0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(Button.HeightProperty, m => Math.Max(16, m.StatusBarHeight - 4));
        button.Classes.Add("ribbon");
        button.Click += (_, _) => StepBy(delta);
        return button;
    }
}
