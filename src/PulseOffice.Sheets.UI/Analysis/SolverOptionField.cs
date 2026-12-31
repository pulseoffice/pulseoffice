using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed record SolverOptionBounds(double Least, double Most, bool Whole = false, double Scale = 1);

public sealed class SolverOptionField : UserControl
{
    static SolverOptionField() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<SolverOptionField>(null);

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new PulseOffice.UI.Controls.Accessibility.FieldAutomationPeer(this, namedByField: true);

    private readonly SolverOptionBounds _bounds;
    private readonly TextBox _box;
    private readonly TextBlock _error;

    public SolverOptionField(ITextCatalog texts, string labelKey, SolverOptionBounds bounds, double value)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));

        var label = new TextBlock
        {
            Text = texts[labelKey],
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        _box = new TextBox
        {
            MinWidth = 0,
            HorizontalContentAlignment = HorizontalAlignment.Right,
        }.Sized(TextBox.WidthProperty, m => m.ControlHeight * 3.6).HoldsCode();
        AutomationProperties.SetName(_box, texts[labelKey]);
        _error = new TextBlock
        {
            Text = texts.Format("solver.option.range", Shown(bounds.Least), Shown(bounds.Most)),
            HorizontalAlignment = HorizontalAlignment.Right,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            IsVisible = false,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);
        row.Children.Add(label);
        Grid.SetColumn(_box, 1);
        row.Children.Add(_box);
        Content = new StackPanel { Children = { row, _error } };

        Show(value);
        _box.TextChanged += (_, _) =>
        {
            _error.IsVisible = Value is null;
            Changed?.Invoke(this, EventArgs.Empty);
        };
    }

    public event EventHandler? Changed;

    public string Text
    {
        get => _box.Text ?? string.Empty;
        set => _box.Text = value;
    }

    public bool ShowsError => _error.IsVisible;

    public double? Value =>
        double.TryParse(_box.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var typed)
        && typed / _bounds.Scale is var value && value >= _bounds.Least && value <= _bounds.Most && (!_bounds.Whole || value == Math.Round(value))
            ? value
            : null;

    public void Show(double value) => _box.Text = Shown(value);

    private string Shown(double value) => (value * _bounds.Scale).ToString(value is > 0 and < 1e-9 ? "0E+0" : "0.############", CultureInfo.CurrentCulture);
}
