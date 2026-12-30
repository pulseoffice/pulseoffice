using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Printing;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Printing;

public sealed class PrintScalingSection
{
    private readonly PrintScaling _initial;
    private readonly ComboBox _mode = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly NumberBox _percent;
    private readonly NumberBox _wide;
    private readonly NumberBox _tall;
    private readonly Control _percentField;
    private readonly Control _fitFields;

    public PrintScalingSection(PrintScaling initial, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _initial = initial ?? throw new ArgumentNullException(nameof(initial));
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var parts = new DialogParts(null);
        _mode.ItemsSource = new[] { texts["page.scale.percent"], texts["page.scale.fit"] };
        _mode.SelectedIndex = initial.Fits ? 1 : 0;
        _percent = new NumberBox(new NumberEntry(new NumericBounds(10, 400), true, culture), Math.Round(initial.Scale * 100), new PulseOffice.UI.Controls.Fields.MeasureUnits(texts).Caption("%"));
        _wide = new NumberBox(new NumberEntry(new NumericBounds(0, 100), true, culture), initial.PagesWide ?? (initial.Fits ? 0 : 1));
        _tall = new NumberBox(new NumberEntry(new NumericBounds(0, 100), true, culture), initial.PagesTall ?? 0);
        Avalonia.Automation.AutomationProperties.SetName(_mode, texts["page.section.scaling"]);
        Avalonia.Automation.AutomationProperties.SetName(_percent, texts["page.scale.value"]);
        Avalonia.Automation.AutomationProperties.SetName(_wide, texts["page.scale.wide"]);
        Avalonia.Automation.AutomationProperties.SetName(_tall, texts["page.scale.tall"]);
        _percentField = parts.Field(texts["page.scale.value"], _percent);
        _fitFields = new StackPanel
        {
            Children = { parts.Field(texts["page.scale.wide"], _wide), parts.Field(texts["page.scale.tall"], _tall) },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Fields = [parts.Field(texts["page.section.scaling"], _mode), _percentField, _fitFields];
        _mode.SelectionChanged += (_, _) => Changed();
        foreach (var box in new[] { _percent, _wide, _tall }) box.ValueCommitted += (_, _) => Changed();
        ShowMode();
    }

    public event EventHandler? ScalingChanged;

    public IReadOnlyList<Control> Fields { get; }

    public int Mode
    {
        get => _mode.SelectedIndex;
        set => _mode.SelectedIndex = value;
    }

    public void Set(double percent, int wide, int tall)
    {
        _percent.Value = percent;
        _wide.Value = wide;
        _tall.Value = tall;
        Changed();
    }

    public PrintScaling Current => _mode.SelectedIndex == 1
        ? new PrintScaling(_initial.Scale, Pages(_wide.Value) ?? (Pages(_tall.Value) is null ? 1 : null), Pages(_tall.Value))
        : new PrintScaling(_percent.Value / 100, null, null);

    public PrintScaling? Chosen => Current == _initial ? null : Current;

    private static int? Pages(double value) => value >= 1 ? (int)Math.Round(value) : null;

    private void Changed()
    {
        ShowMode();
        ScalingChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ShowMode()
    {
        var fit = _mode.SelectedIndex == 1;
        _percentField.IsVisible = !fit;
        _fitFields.IsVisible = fit;
    }
}
