using PulseOffice.UI.Controls.Choices;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fields;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class NumberBoxSlotFactory : IRibbonSlotFactory
{
    public bool Accepts(RibbonItem item) => item.Control is NumberBoxSpec;

    public RibbonSlot Create(RibbonItem item, RibbonShape shape, RibbonForm form, RibbonBuildContext context) =>
        new NumberBoxSlot(item, form, context);
}

public sealed class NumberBoxSlot : RibbonSlot
{
    private readonly TextBox _box = new();
    private bool _edited;
    private bool _showing;

    public NumberBoxSlot(RibbonItem item, RibbonForm form, RibbonBuildContext context)
        : base(item, form, context) => Initialise();

    private NumberBoxSpec Spec => (NumberBoxSpec)Item.Control!;

    private UnitCaption? Unit => new MeasureUnits(Context.Texts).Caption(Spec.Unit);

    protected override Control Build()
    {
        _box.Classes.Add("ribbonNumber");
        _box.Classes.Add("measure");
        _box.Width = Context.Metrics.Scaled(Spec.Width) - 18;
        _box.Height = Context.ItemHeight - 2;
        _box.MinHeight = 0;
        _box.FontSize = Context.Metrics.FontSize;
        _box.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
        _box.VerticalContentAlignment = VerticalAlignment.Center;

        _box.KeyDown += (_, args) =>
        {
            if (args.Key is Key.Enter or Key.Tab)
            {
                Commit(inPlace: false);
                args.Handled = true;
            }
            else if (args.Key == Key.Escape)
            {
                ShowCurrent();
                args.Handled = true;
            }
        };

        _box.TextChanged += (_, _) => _edited |= !_showing;
        _box.LostFocus += (_, _) =>
        {
            if (_edited) Commit(inPlace: true);
            Update();
        };

        var arrow = Context.Flat(Context.Chevron(0.6), width: 16, height: Context.ItemHeight - 2);
        arrow.Padding = default;
        ToolTip.SetTip(arrow, Item.Title);
        Avalonia.Automation.AutomationProperties.SetName(arrow, Item.Title);
        arrow.CornerRadius = new CornerRadius(0, Context.Metrics.RadiusTight, Context.Metrics.RadiusTight, 0);

        var frame = new Border
        {
            CornerRadius = new CornerRadius(Context.Metrics.RadiusTight),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _box, arrow } },
        };
        frame.Classes.Add("ribbonField");

        Flyout? flyout = null;
        flyout = Context.Popover(Presets);
        arrow.Click += (_, _) => Context.Dismissal.Toggle(flyout!, frame);

        Control Presets()
        {
            var list = new StackPanel { Spacing = 0, MinWidth = Context.Metrics.Scaled(Spec.Width) };

            foreach (var preset in Spec.Presets)
            {
                var option = Context.Flat(new TextBlock
                {
                    Text = Format(preset),
                    FontSize = Context.Metrics.FontSize,
                    VerticalAlignment = VerticalAlignment.Center,
                });

                option.HorizontalAlignment = HorizontalAlignment.Stretch;
                option.HorizontalContentAlignment = HorizontalAlignment.Left;
                option.Padding = new Thickness(Context.Metrics.SpacingSmall, 0);
                option.MarkChosen(Spec.Current() is { } current && Math.Abs(current - preset) < 0.001);
                option.Click += (_, _) =>
                {
                    flyout?.Hide();
                    Context.Invoke(Item.Command, preset);
                };

                list.Children.Add(option);
            }

            return list;
        }

        return frame;
    }

    protected override void Update()
    {
        if (!_box.IsFocused) ShowCurrent();

        ToolTip.SetTip(this, Context.Tooltip(Item));
    }

    private void Commit(bool inPlace)
    {
        _edited = false;
        var text = WithoutUnit(_box.Text ?? string.Empty);

        if ((double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            && double.IsFinite(value))
        {
            var clamped = Math.Clamp(value, Spec.Minimum, Spec.Maximum);
            if (inPlace) Context.InvokeInPlace(Item.Command, clamped);
            else Context.Invoke(Item.Command, clamped);
            Show(Format(clamped));
        }
        else
            ShowCurrent();
    }

    private string WithoutUnit(string text) =>
        TypedMeasure.Split(text, CultureInfo.CurrentCulture) is { Unit.Length: > 0 } typed && Unit?.Answers(typed.Unit) == true ? typed.Number : text.Trim();

    private void ShowCurrent() => Show(Spec.Current() is { } value ? Format(value) : string.Empty);

    private void Show(string text)
    {
        _showing = true;
        _box.Text = text;
        _showing = false;
        _edited = false;
    }

    private string Format(double value)
    {
        var number = value.ToString("0.#", CultureInfo.CurrentCulture);
        if (Unit is not { } unit) return number;
        return Spec.Unit == "%" ? PercentText.Around(number, CultureInfo.CurrentCulture) : $"{number} {unit.Label}";
    }
}
