using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.Presentations.UI;

public sealed class DeckColumns : Grid
{
    public const double NarrowestStage = 320;

    public const double NarrowestWithInspector = 760;

    public const double ComfortableStageBesideInspector = 640;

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
        inspector.IsVisible = false;
        Children.AddRange([rail, stage, inspector]);
    }

    private bool _inspectorOpen;

    public bool InspectorOpen
    {
        get => _inspectorOpen;
        set
        {
            if (_inspectorOpen == value) return;
            _inspectorOpen = value;
            _inspector.IsVisible = value;
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (double.IsFinite(constraint.Width)) _inspector.IsVisible = _inspectorOpen && InspectorFits(constraint.Width);
        else _inspector.IsVisible = _inspectorOpen;
        if (_rail.IsVisible && double.IsFinite(constraint.Width))
        {
            _inspector.Measure(constraint);
            _fitRail(constraint.Width - _inspector.DesiredSize.Width - StageReserve());
        }

        return base.MeasureOverride(constraint);
    }

    private PulseOffice.UI.Controls.ISidePanelHost? _sidePanel;

    private bool SharesTheRow() => _sidePanel?.IsOpen == true;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _sidePanel = TopLevel.GetTopLevel(this) is { } top
            ? Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(top).OfType<PulseOffice.UI.Controls.ISidePanelHost>().FirstOrDefault()
            : null;
        if (_sidePanel is not null) _sidePanel.Changed += OnSidePanelChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_sidePanel is not null) _sidePanel.Changed -= OnSidePanelChanged;
        _sidePanel = null;
    }

    private double StageReserve() => _inspector.IsVisible && SharesTheRow() ? ComfortableStageBesideInspector : NarrowestStage;

    private void OnSidePanelChanged(object? sender, EventArgs e) => InvalidateMeasure();

    private bool InspectorFits(double width)
    {
        if (width < NarrowestWithInspector) return false;
        if (!_rail.IsVisible || !SharesTheRow()) return true;
        var inspector = double.IsFinite(_inspector.Width) ? _inspector.Width : 0;
        return width - inspector - DeckPaneSettings.NarrowestPane >= ComfortableStageBesideInspector;
    }
}
