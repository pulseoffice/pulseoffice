using PulseOffice.UI.Theming;
using Avalonia.Controls;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts;

public sealed class ChartSeriesFormatEditor : UserControl
{
    private const int SmallestMarker = 2;
    private const int LargestMarker = 72;

    private static readonly LineDash[] Dashes = [LineDash.Solid, LineDash.Dash, LineDash.Dot, LineDash.DashDot];

    private static readonly MarkerSymbol[] Markers =
    [
        MarkerSymbol.Automatic, MarkerSymbol.None, MarkerSymbol.Circle, MarkerSymbol.Square, MarkerSymbol.Diamond, MarkerSymbol.Triangle,
        MarkerSymbol.Cross, MarkerSymbol.Star, MarkerSymbol.Plus, MarkerSymbol.Dash, MarkerSymbol.Dot,
    ];

    private static readonly TrendlineKind?[] Trendlines =
    [
        null, TrendlineKind.Linear, TrendlineKind.Exponential, TrendlineKind.Logarithmic, TrendlineKind.Polynomial, TrendlineKind.Power, TrendlineKind.MovingAverage,
    ];

    private static readonly ErrorBarKind?[] ErrorBarKinds =
    [
        null, ErrorBarKind.FixedValue, ErrorBarKind.Percentage, ErrorBarKind.StandardDeviation, ErrorBarKind.StandardError, ErrorBarKind.Custom,
    ];

    private static readonly ErrorBarDirection[] Directions = [ErrorBarDirection.Both, ErrorBarDirection.Plus, ErrorBarDirection.Minus];

    private const int LowestOrder = 2;
    private const int HighestOrder = 6;

    private readonly ChartEditorFields _fields;
    private readonly List<ChartSeriesFormat> _formats;
    private readonly List<string?> _colours;
    private readonly ColorFieldControl _colour;
    private readonly ComboBox _series;
    private readonly ComboBox _type;
    private readonly Control _typeField;
    private readonly IReadOnlyList<ChartType> _seriesTypes = new ChartCombination().SeriesTypes;
    private List<ChartType>? _types;
    private int _count;
    private readonly TextBox _lineWidth;
    private readonly ComboBox _dash;
    private readonly ComboBox _marker;
    private readonly TextBox _markerSize;
    private readonly CheckBox _secondary;
    private readonly ComboBox _trendline;
    private readonly ComboBox _errorBars;
    private readonly TextBox _errorAmount;
    private readonly TextBox _order;
    private readonly TextBox _period;
    private readonly TextBox _forward;
    private readonly TextBox _backward;
    private readonly TextBox _intercept;
    private readonly CheckBox _equation;
    private readonly CheckBox _rSquared;
    private readonly TextBox _trendlineName;
    private readonly ComboBox _direction;
    private readonly CheckBox _endCaps;
    private readonly TextBox _plusRange;
    private readonly TextBox _minusRange;
    private readonly TextBox _labelCells;
    private readonly ComboBox _xErrorBars;
    private readonly TextBox _xErrorAmount;
    private readonly Control _orderField;
    private readonly Control _periodField;
    private readonly Control _trendlineOptions;
    private readonly Control _errorOptions;
    private readonly Control _customRanges;
    private readonly Control _horizontalErrors;
    private readonly TextBox _point;
    private readonly ColorFieldControl _pointColour;
    private readonly TextBox _explosion;
    private int _shown;
    private bool _loading;

    public ChartSeriesFormatEditor(ChartEditorFields fields, IReadOnlyList<ChartSeriesFormat>? formats, IReadOnlyList<string> names, IReadOnlyList<string?>? colours = null, IReadOnlyList<ChartType>? types = null)
    {
        _fields = fields ?? throw new ArgumentNullException(nameof(fields));
        _formats = new List<ChartSeriesFormat>(formats ?? Array.Empty<ChartSeriesFormat>());
        _colours = new List<string?>(colours ?? Array.Empty<string?>());
        _colour = new ColorFieldControl(string.Empty, true, fields.Texts, emptyKey: "colour.automatic");
        _colour.Changed += (_, _) => ColourEdited();
        Avalonia.Automation.AutomationProperties.SetName(_colour, fields.Texts["chart.series.colour"]);
        _series = new ComboBox { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, ItemTemplate = fields.Trimmed };
        _series.SelectionChanged += (_, _) => SeriesChosen();
        Avalonia.Automation.AutomationProperties.SetName(_series, fields.Texts["chart.series.choose"]);
        _types = types is null ? null : [.. types];
        _type = fields.Choice("chart.type", _seriesTypes.Select(type => $"chart.type.{fields.Lower(type.ToString())}"), TypeChosen);
        _typeField = fields.Field("chart.type", _type);
        _typeField.IsVisible = false;
        _lineWidth = fields.Number("chart.series.lineWidth", Edited);
        _dash = fields.Choice("chart.series.dash", Dashes.Select(dash => $"chart.dash.{fields.Lower(dash.ToString())}"), Edited);
        _marker = fields.Choice("chart.series.marker", Markers.Select(marker => $"chart.marker.{fields.Lower(marker.ToString())}"), Edited);
        _markerSize = fields.Number("chart.series.markerSize", Edited);
        _secondary = fields.Check("chart.series.secondaryAxis", Edited);
        _trendline = fields.Choice("chart.trendline", Trendlines.Select(kind => kind is { } chosen ? $"chart.trendline.{fields.Lower(chosen.ToString())}" : "chart.trendline.none"), Edited);
        _errorBars = fields.Choice("chart.errorBars", ErrorBarKinds.Select(ErrorBarKey), Edited);
        _errorAmount = fields.Number("chart.errorBars.amount", Edited);
        _order = fields.Number("chart.trendline.order", Edited);
        _period = fields.Number("chart.trendline.period", Edited);
        _forward = fields.Number("chart.trendline.forward", Edited);
        _backward = fields.Number("chart.trendline.backward", Edited);
        _intercept = fields.Number("chart.trendline.intercept", Edited);
        _equation = fields.Check("chart.trendline.equation", Edited);
        _rSquared = fields.Check("chart.trendline.rSquared", Edited);
        _trendlineName = fields.Text("chart.trendline.name", "chart.trendline.name.automatic", Edited);
        _direction = fields.Choice("chart.errorBars.direction", Directions.Select(direction => $"chart.errorBars.direction.{fields.Lower(direction.ToString())}"), Edited);
        _endCaps = fields.Check("chart.errorBars.endCaps", Edited);
        _plusRange = fields.Text("chart.errorBars.plusRange", "chart.errorBars.range.placeholder", Edited);
        _minusRange = fields.Text("chart.errorBars.minusRange", "chart.errorBars.range.placeholder", Edited);
        _labelCells = fields.Text("chart.labels.cellRange", "chart.errorBars.range.placeholder", Edited);
        _xErrorBars = fields.Choice("chart.errorBars.x", ErrorBarKinds[..^1].Select(ErrorBarKey), Edited);
        _xErrorAmount = fields.Number("chart.errorBars.x.amount", Edited);
        _orderField = fields.Field("chart.trendline.order", _order);
        _periodField = fields.Field("chart.trendline.period", _period);
        _trendlineOptions = new StackPanel
        {
            Children =
            {
                _orderField,
                _periodField,
                fields.Pair(fields.Field("chart.trendline.forward", _forward), fields.Field("chart.trendline.backward", _backward)),
                fields.Field("chart.trendline.intercept", _intercept),
                fields.Pair(_equation, _rSquared),
                fields.Field("chart.trendline.name", _trendlineName),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _customRanges = fields.Pair(fields.Field("chart.errorBars.plusRange", _plusRange), fields.Field("chart.errorBars.minusRange", _minusRange));
        _errorOptions = new StackPanel
        {
            Children =
            {
                fields.Field("chart.errorBars.amount", _errorAmount),
                fields.Pair(fields.Field("chart.errorBars.direction", _direction), _endCaps),
                _customRanges,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _horizontalErrors = new StackPanel
        {
            Children = { fields.Field("chart.errorBars.x", _xErrorBars), fields.Field("chart.errorBars.x.amount", _xErrorAmount) },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _point = fields.Number("chart.point.number", PointChosen);
        _point.PlaceholderText = fields.Texts["chart.point.none"];
        _pointColour = new ColorFieldControl(string.Empty, true, fields.Texts, emptyKey: "colour.automatic");
        _pointColour.Changed += (_, _) => PointEdited();
        Avalonia.Automation.AutomationProperties.SetName(_pointColour, fields.Texts["chart.point.colour"]);
        _explosion = fields.Number("chart.point.explosion", PointEdited);

        Content = new StackPanel
        {
            Children =
            {
                fields.Field("chart.series.choose", _series),
                _typeField,
                fields.Field("chart.series.colour", _colour),
                fields.Pair(fields.Field("chart.series.lineWidth", _lineWidth), fields.Field("chart.series.dash", _dash)),
                fields.Pair(fields.Field("chart.series.marker", _marker), fields.Field("chart.series.markerSize", _markerSize)),
                _secondary,
                fields.Field("chart.trendline", _trendline),
                _trendlineOptions,
                fields.Field("chart.errorBars", _errorBars),
                _errorOptions,
                _horizontalErrors,
                fields.Field("chart.labels.cellRange", _labelCells),
                fields.Field("chart.point.number", _point),
                fields.Pair(fields.Field("chart.point.colour", _pointColour), fields.Field("chart.point.explosion", _explosion)),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        ShowSeries(names);
    }

    public event EventHandler? Changed;

    public event EventHandler? ShownChanged;

    public IReadOnlyList<ChartSeriesFormat> Formats => _formats;

    public IReadOnlyList<string?> Colours => _colours;

    public IReadOnlyList<ChartType>? Types => _types;

    public bool OffersSeriesType => _typeField.IsVisible;

    public ChartType ShownType => TypeOf(_shown);

    public void ChooseType(ChartType type) => _type.SelectedIndex = _seriesTypes.ToList().IndexOf(type);

    public int Shown => _shown;

    public bool OffersHorizontalErrorBars => _horizontalErrors.IsVisible;

    public void ShowFor(ChartType type)
    {
        _horizontalErrors.IsVisible = type is ChartType.Scatter or ChartType.ScatterWithLines or ChartType.Bubble;
        _typeField.IsVisible = type is ChartType.ColumnLine;
    }

    public void Choose(int series) => _series.SelectedIndex = series;

    public void ShowSeries(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        while (_formats.Count < names.Count) _formats.Add(ChartSeriesFormat.Plain);
        while (_colours.Count < names.Count) _colours.Add(null);
        _count = names.Count;
        _loading = true;
        _series.ItemsSource = names.Select((name, index) => string.IsNullOrWhiteSpace(name)
            ? string.Format(_fields.Culture, _fields.Texts["chart.series.fallback"], index + 1)
            : name).ToArray();
        _shown = names.Count == 0 ? 0 : Math.Clamp(_shown, 0, names.Count - 1);
        _series.SelectedIndex = names.Count == 0 ? -1 : _shown;
        _loading = false;
        IsEnabled = names.Count > 0;
        Load();
    }

    private ChartType TypeOf(int series) =>
        _types is { Count: > 0 } types ? series < types.Count ? types[series] : ChartType.Column
        : series == _count - 1 ? ChartType.Line : ChartType.Column;

    private void TypeChosen()
    {
        if (_loading || _shown >= _count || _type.SelectedIndex < 0) return;
        var types = Enumerable.Range(0, _count).Select(TypeOf).ToList();
        types[_shown] = _seriesTypes[_type.SelectedIndex];
        _types = types;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SeriesChosen()
    {
        if (_loading || _series.SelectedIndex < 0) return;
        _shown = _series.SelectedIndex;
        Load();
        ShownChanged?.Invoke(this, EventArgs.Empty);
    }

    private ChartSeriesFormat Current => _shown < _formats.Count ? _formats[_shown] : ChartSeriesFormat.Plain;

    private void Load()
    {
        _loading = true;
        var format = Current;
        _colour.Select(_shown < _colours.Count ? _colours[_shown] : null);
        _type.SelectedIndex = _seriesTypes.ToList().IndexOf(TypeOf(_shown));
        _lineWidth.Text = _fields.Shown(format.LineWidthPoints);
        _dash.SelectedIndex = Math.Max(0, Array.IndexOf(Dashes, format.Dash));
        _marker.SelectedIndex = Math.Max(0, Array.IndexOf(Markers, format.Marker));
        _markerSize.Text = format.MarkerSize is { } size ? size.ToString(_fields.Culture) : string.Empty;
        _secondary.IsChecked = format.SecondaryAxis;
        _trendline.SelectedIndex = Math.Max(0, Array.IndexOf(Trendlines, format.Trendline?.Kind));
        var trend = format.Trendline;
        _order.Text = trend is null ? string.Empty : trend.EffectiveOrder.ToString(_fields.Culture);
        _period.Text = trend is null ? string.Empty : trend.EffectivePeriod.ToString(_fields.Culture);
        _forward.Text = trend is { Forward: not 0 } ? _fields.Shown(trend.Forward) : string.Empty;
        _backward.Text = trend is { Backward: not 0 } ? _fields.Shown(trend.Backward) : string.Empty;
        _intercept.Text = _fields.Shown(trend?.Intercept);
        _equation.IsChecked = trend?.DisplayEquation == true;
        _rSquared.IsChecked = trend?.DisplayRSquared == true;
        _trendlineName.Text = trend?.Name ?? string.Empty;
        var bars = format.ErrorBars;
        _errorBars.SelectedIndex = Math.Max(0, Array.IndexOf(ErrorBarKinds, bars?.Kind));
        _errorAmount.Text = _fields.Shown(bars?.Value);
        _direction.SelectedIndex = Math.Max(0, Array.IndexOf(Directions, bars?.Direction ?? ErrorBarDirection.Both));
        _endCaps.IsChecked = bars?.EndCaps ?? true;
        _plusRange.Text = bars?.Plus?.Reference ?? string.Empty;
        _minusRange.Text = bars?.Minus?.Reference ?? string.Empty;
        _xErrorBars.SelectedIndex = Math.Max(0, Array.IndexOf(ErrorBarKinds, format.XErrorBars?.Kind));
        _xErrorAmount.Text = _fields.Shown(format.XErrorBars?.Value);
        _labelCells.Text = format.LabelCells?.Reference ?? string.Empty;
        _loaded = Chosen();
        _loading = false;
        Arrange();
        LoadPoint();
    }

    public int? ChosenPoint => _fields.Parsed(_point) is { } number && number >= 1 && number <= MostPoints ? (int)Math.Round(number) - 1 : null;

    private const int MostPoints = 100_000;

    public void ChoosePoint(int? point) => _point.Text = point is { } index ? (index + 1).ToString(_fields.Culture) : string.Empty;

    private void PointChosen()
    {
        if (_loading) return;
        LoadPoint();
    }

    private void LoadPoint()
    {
        _loading = true;
        var point = ChosenPoint is { } index ? Current.Point(index) : null;
        _pointColour.IsEnabled = point is not null;
        _explosion.IsEnabled = point is not null;
        _pointColour.Select(point?.ColorHex);
        _explosion.Text = point is { ExplosionPercent: > 0 } exploded ? exploded.ExplosionPercent.ToString(_fields.Culture) : string.Empty;
        _loading = false;
    }

    private void PointEdited()
    {
        if (_loading || _shown >= _formats.Count || ChosenPoint is not { } index) return;
        var explosion = _fields.Parsed(_explosion) is > 0 and var percent ? (int)Math.Round(Math.Min(percent, ChartPointFormats.MaximumExplosion)) : 0;
        var edited = Current.WithPoint(new ChartPointFormat(index)
        {
            ColorHex = _pointColour.Value.Length > 0 ? _pointColour.Value : null,
            ExplosionPercent = explosion,
        });
        if (edited == Current) return;
        _formats[_shown] = edited;
        _loaded = Chosen();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void ColourEdited()
    {
        if (_loading || _shown >= _colours.Count) return;
        var colour = _colour.Value.Length > 0 ? _colour.Value : null;
        if (_colours[_shown] == colour) return;
        _colours[_shown] = colour;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Edited()
    {
        if (_loading || _shown >= _formats.Count) return;
        var chosen = Chosen();
        if (chosen == _loaded) return;
        _loaded = chosen;
        _formats[_shown] = chosen;
        Arrange();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private ChartSeriesFormat? _loaded;

    private ChartSeriesFormat Chosen()
    {
        var size = _fields.Parsed(_markerSize);
        return Current with
        {
            LineWidthPoints = _fields.Parsed(_lineWidth) is > 0 and var width ? width : null,
            Dash = _dash.SelectedIndex >= 0 && _dash.SelectedIndex < Dashes.Length ? Dashes[_dash.SelectedIndex] : LineDash.Solid,
            Marker = _marker.SelectedIndex >= 0 && _marker.SelectedIndex < Markers.Length ? Markers[_marker.SelectedIndex] : MarkerSymbol.Automatic,
            MarkerSize = size is { } chosen ? Math.Clamp((int)Math.Round(chosen), SmallestMarker, LargestMarker) : null,
            SecondaryAxis = _secondary.IsChecked == true,
            Trendline = ChosenTrendline(Current.Trendline),
            ErrorBars = ChosenErrorBars(Current.ErrorBars),
            XErrorBars = ChosenXErrorBars(Current.XErrorBars),
            LabelCells = _fields.Cleaned(_labelCells) is { } labels
                ? Current.LabelCells is { } kept && kept.Reference == labels ? kept : new ChartLabelCells(labels, [])
                : null,
        };
    }

    private void Arrange()
    {
        var trend = _trendline.SelectedIndex > 0 && _trendline.SelectedIndex < Trendlines.Length ? Trendlines[_trendline.SelectedIndex] : null;
        _trendlineOptions.IsVisible = trend is not null;
        _orderField.IsVisible = trend == TrendlineKind.Polynomial;
        _periodField.IsVisible = trend == TrendlineKind.MovingAverage;
        var bars = _errorBars.SelectedIndex > 0 && _errorBars.SelectedIndex < ErrorBarKinds.Length ? ErrorBarKinds[_errorBars.SelectedIndex] : null;
        _errorOptions.IsVisible = bars is not null;
        _errorAmount.IsEnabled = bars is not (ErrorBarKind.Custom or ErrorBarKind.StandardError);
        _customRanges.IsVisible = bars == ErrorBarKind.Custom;
        _xErrorAmount.IsEnabled = _xErrorBars.SelectedIndex > 0;
    }

    private string ErrorBarKey(ErrorBarKind? kind) =>
        kind is { } chosen ? $"chart.errorBars.{_fields.Lower(chosen.ToString())}" : "chart.errorBars.none";

    private ChartTrendline? ChosenTrendline(ChartTrendline? original)
    {
        var index = _trendline.SelectedIndex;
        if (index <= 0 || index >= Trendlines.Length || Trendlines[index] is not { } kind) return null;
        var start = original is { } kept && kept.Kind == kind ? kept : new ChartTrendline(kind);
        return start with
        {
            Order = _fields.Parsed(_order) is { } order ? Math.Clamp((int)Math.Round(order), LowestOrder, HighestOrder) : start.Order,
            Period = _fields.Parsed(_period) is { } period ? Math.Max(2, (int)Math.Round(period)) : start.Period,
            Forward = Math.Max(0, _fields.Parsed(_forward) ?? 0),
            Backward = Math.Max(0, _fields.Parsed(_backward) ?? 0),
            Intercept = _fields.Parsed(_intercept),
            DisplayEquation = _equation.IsChecked == true,
            DisplayRSquared = _rSquared.IsChecked == true,
            Name = _fields.Cleaned(_trendlineName),
        };
    }

    private ChartErrorBars? ChosenXErrorBars(ChartErrorBars? original)
    {
        var index = _xErrorBars.SelectedIndex;
        if (index <= 0 || index >= ErrorBarKinds.Length - 1 || ErrorBarKinds[index] is not { } kind) return null;
        var amount = _fields.Parsed(_xErrorAmount) ?? (kind == ErrorBarKind.Percentage ? 5 : 1);
        return original is { } kept && kept.Kind == kind ? kept with { Value = amount } : new ChartErrorBars(kind, amount);
    }

    private ChartErrorBars? ChosenErrorBars(ChartErrorBars? original)
    {
        var index = _errorBars.SelectedIndex;
        if (index <= 0 || index >= ErrorBarKinds.Length || ErrorBarKinds[index] is not { } kind) return null;
        var amount = kind == ErrorBarKind.Custom ? 0 : _fields.Parsed(_errorAmount) ?? (kind == ErrorBarKind.Percentage ? 5 : 1);
        var start = original is { } kept && kept.Kind == kind ? kept with { Value = amount } : new ChartErrorBars(kind, amount);
        return start with
        {
            Direction = _direction.SelectedIndex >= 0 && _direction.SelectedIndex < Directions.Length ? Directions[_direction.SelectedIndex] : ErrorBarDirection.Both,
            EndCaps = _endCaps.IsChecked != false,
            Plus = kind == ErrorBarKind.Custom ? Range(_plusRange, start.Plus) : start.Plus,
            Minus = kind == ErrorBarKind.Custom ? Range(_minusRange, start.Minus) : start.Minus,
        };
    }

    private ChartErrorValues? Range(TextBox box, ChartErrorValues? kept)
    {
        var reference = _fields.Cleaned(box);
        if (reference is null) return null;
        return kept is not null && string.Equals(kept.Reference, reference, StringComparison.Ordinal) ? kept : new ChartErrorValues(reference, []);
    }
}
