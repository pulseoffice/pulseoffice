using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.Presentations.UI;

public sealed class DeckColumns : Grid
{
    public const double NarrowestStage = 320;

    public const double NarrowestWithInspector = 760;

    private readonly Control _rail;
    private readonly Control _inspector;
    private readonly Action<double> _fitRail;

    public DeckColumns(Control rail, Control stage, Control inspector, Action<double> fitRail)
    {
        _rail = rail ?? throw new ArgumentNullException(nameof(rail));
        _inspector = inspector ?? throw new ArgumentNullException(nameof(inspector));
        _fitRail = fitRail ?? throw new ArgumentNullException(nameof(fitRail));
        ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto");
        SetColumn(stage, 1);
        SetColumn(inspector, 2);
        Children.AddRange([rail, stage, inspector]);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (double.IsFinite(constraint.Width)) _inspector.IsVisible = constraint.Width >= NarrowestWithInspector;
        if (_rail.IsVisible && double.IsFinite(constraint.Width))
        {
            _inspector.Measure(constraint);
            _fitRail(constraint.Width - _inspector.DesiredSize.Width - NarrowestStage);
        }

        return base.MeasureOverride(constraint);
    }
}
