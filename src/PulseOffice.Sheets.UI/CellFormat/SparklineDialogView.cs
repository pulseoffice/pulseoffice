using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.CellFormat;

public sealed record SparklineSource(CellRange Range, string? Sheet);

public sealed record SparklineDialogStart(string Destination, string Dates, SparklineGroup Group);

public sealed record SparklineDialogResult(string Data, string Destination, SparklineKind Kind, SparklineStyle Style, bool SameScale)
{
    public SparklineEmptyCells EmptyCells { get; init; }

    public bool ShowHidden { get; init; }

    public bool RightToLeft { get; init; }

    public SparklineAxisBound MinimumAxis { get; init; } = SparklineAxisBound.Individual;

    public SparklineAxisBound MaximumAxis { get; init; } = SparklineAxisBound.Individual;

    public double? ManualMinimum { get; init; }

    public double? ManualMaximum { get; init; }

    public string Dates { get; init; } = string.Empty;
}

public sealed class SparklineDialogServices(ISparklinePainter painter, ISparklineData data, IGalleryNavigator navigator)
{
    public ISparklinePainter Painter { get; } = painter ?? throw new ArgumentNullException(nameof(painter));

    public ISparklineData Data { get; } = data ?? throw new ArgumentNullException(nameof(data));

    public IGalleryNavigator Navigator { get; } = navigator ?? throw new ArgumentNullException(nameof(navigator));
}

public sealed class SparklineSample(ISparklinePainter painter, Func<SparklinePoints> points, Func<SparklineKind> kind, Func<SparklineStyle> style) : PictureSurface
{
    private static readonly IBrush Paper = new ImmutableSolidColorBrush(Colors.White);
    private static readonly IPen Grid = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB)), 1);

    public override void Render(DrawingContext context)
    {
        var box = new Rect(Bounds.Size).Deflate(0.5);
        if (box.Width <= 4 || box.Height <= 4) return;
        context.DrawRectangle(Paper, Grid, box);
        painter.Paint(context, box.Deflate(new Thickness(4, 3)), points(), kind(), style());
    }
}

public sealed class SparklineKindPainter(ISparklinePainter painter, Func<SparklinePoints> points, Func<SparklineStyle> style) : IThumbnailPainter<SparklineKind>
{
    public Control Create(SparklineKind item, Size size) => new SparklineSample(painter, points, () => item, style) { Height = size.Height };

    public void Repaint(Control thumbnail, SparklineKind item) => thumbnail.InvalidateVisual();
}

public sealed class SparklineDialogView : UserControl, IDialogContent, IDialogFooterOwner, IDialogSizeHint
{
    private static readonly string[] Colours = ["#2563EB", "#16A34A", "#DC2626", "#EA580C", "#7C3AED", "#0F172A", "#64748B"];

    private readonly Worksheet _sheet;
    private readonly Func<string, SparklineSource?> _read;
    private readonly SparklineDialogServices _services;
    private readonly RangeFieldControl _data;
    private readonly RangeFieldControl _destination;
    private readonly RangeFieldControl _dates;
    private readonly SparklineBoundField _minimum;
    private readonly SparklineBoundField _maximum;
    private readonly ThumbnailGallery<SparklineKind> _kinds;
    private readonly SparklineSample _preview;
    private readonly CheckBox _showHidden;
    private readonly CheckBox _rightToLeft;
    private readonly ComboBox _emptyCells;
    private readonly DialogFooter _footer;
    private readonly TwoPaneDialogLayout _layout;
    private SparklineKind _kind = SparklineKind.Line;
    private SparklineStyle _style = new();

    public SparklineDialogView(
        Worksheet sheet, string data, IReferenceSource ranges, Func<string, SparklineSource?> read, SparklineDialogServices services, ITextCatalog texts,
        SparklineDialogStart? start = null)
    {
        _sheet = sheet ?? throw new ArgumentNullException(nameof(sheet));
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        ArgumentNullException.ThrowIfNull(texts);
        var initial = start?.Group ?? new SparklineGroup { Id = "new", Sparklines = [], SameScale = false };
        _kind = initial.Kind;
        _style = initial.Style;

        _data = new RangeFieldControl(new RangeField("data", texts["sparkline.data"], data, ranges), texts);
        _destination = new RangeFieldControl(new RangeField("destination", texts["sparkline.destination"], start?.Destination ?? string.Empty, ranges), texts);
        _dates = new RangeFieldControl(new RangeField("dates", texts["sparkline.dates"], start?.Dates ?? string.Empty, ranges) { Optional = true }, texts);
        _dates.LostFocus += (_, _) => Refresh();

        _kinds = new ThumbnailGallery<SparklineKind>(
        [
            new(SparklineKind.Line, texts["sparkline.kind.line"]),
            new(SparklineKind.Column, texts["sparkline.kind.column"]),
            new(SparklineKind.Stacked, texts["sparkline.kind.stacked"]),
        ], new SparklineKindPainter(services.Painter, ShownPoints, () => _style), services.Navigator,
            new ThumbnailGalleryOptions { TileWidth = 112, ThumbnailHeight = 40, Columns = 3, FrameRadius = m => m.RadiusTight, AccessibleName = texts["sparkline.kind"] });
        _kinds.Select(_kind);
        _kinds.SelectionChanged += (_, kind) =>
        {
            _kind = kind;
            Refresh();
        };

        _preview = new SparklineSample(services.Painter, ShownPoints, () => _kind, () => _style).Sized(SparklineSample.HeightProperty, m => m.Scaled(56)).Sized(SparklineSample.WidthProperty, m => m.Scaled(200));
        AutomationProperties.SetName(_preview, texts["format.preview"]);
        _data.LostFocus += (_, _) => Refresh();
        _data.KeyUp += (_, _) => Refresh();

        var colour = Strip(texts, texts["sparkline.colour"], _style.ColorHex, value => _style with { ColorHex = value });
        SparklinePointRow[] points =
        [
            Point(texts, "sparkline.point.negative", "sparkline.negativeColour", _style.ShowNegative, _style.NegativeHex,
                value => _style with { ShowNegative = value }, value => _style with { NegativeHex = value }),
            Point(texts, "sparkline.point.markers", "sparkline.markerColour", _style.ShowMarkers, _style.MarkerHex,
                value => _style with { ShowMarkers = value }, value => _style with { MarkerHex = value }),
            Point(texts, "sparkline.point.high", "sparkline.highColour", _style.ShowHighPoint, _style.HighHex ?? _style.MarkerHex,
                value => _style with { ShowHighPoint = value }, value => _style with { HighHex = value }),
            Point(texts, "sparkline.point.low", "sparkline.lowColour", _style.ShowLowPoint, _style.LowHex ?? _style.MarkerHex,
                value => _style with { ShowLowPoint = value }, value => _style with { LowHex = value }),
            Point(texts, "sparkline.point.first", "sparkline.firstColour", _style.ShowFirstPoint, _style.FirstHex ?? _style.MarkerHex,
                value => _style with { ShowFirstPoint = value }, value => _style with { FirstHex = value }),
            Point(texts, "sparkline.point.last", "sparkline.lastColour", _style.ShowLastPoint, _style.LastHex ?? _style.MarkerHex,
                value => _style with { ShowLastPoint = value }, value => _style with { LastHex = value }),
            Point(texts, "sparkline.axis", "sparkline.axisColour", _style.ShowAxis, _style.AxisHex,
                value => _style with { ShowAxis = value }, value => _style with { AxisHex = value }),
        ];
        PointRows = points;

        _emptyCells = new ComboBox
        {
            ItemsSource = new[] { texts["sparkline.emptyCells.gap"], texts["sparkline.emptyCells.asZero"], texts["sparkline.emptyCells.span"] },
            SelectedIndex = (int)initial.EmptyCells,
        };
        AutomationProperties.SetName(_emptyCells, texts["sparkline.emptyCells"]);
        _emptyCells.SelectionChanged += (_, _) => Refresh();
        _showHidden = new CheckBox { Content = texts["sparkline.showHidden"], IsChecked = initial.ShowHidden };
        _showHidden.IsCheckedChanged += (_, _) => Refresh();
        _rightToLeft = new CheckBox { Content = texts["sparkline.rightToLeft"], IsChecked = initial.RightToLeft };
        _rightToLeft.IsCheckedChanged += (_, _) => Refresh();

        _minimum = new SparklineBoundField(texts["sparkline.minimum"], initial.MinimumAxis, initial.ManualMinimum, texts);
        _minimum.Changed += (_, _) => Refresh();
        _maximum = new SparklineBoundField(texts["sparkline.maximum"], initial.MaximumAxis, initial.ManualMaximum, texts);
        _maximum.Changed += (_, _) => Refresh();

        var layout = new TwoPaneDialogLayout() { Explanation = texts["sparkline.explanation"], Preview = _preview };
        var source = layout.AddSection(texts["sparkline.section.data"]);
        source.Add(texts["sparkline.data"], _data, editorWidth: 240);
        source.Add(texts["sparkline.destination"], _destination, editorWidth: 240);
        source.Add(texts["sparkline.dates"], _dates, editorWidth: 240);
        var type = layout.AddSection(texts["sparkline.kind"]);
        type.Add(null, _kinds, DialogRowKind.Wide, editorWidth: 360);
        var look = layout.AddSection(texts["sparkline.section.style"]);
        look.Add(texts["sparkline.colour"], colour);
        var marks = layout.AddSection(texts["sparkline.section.points"]);
        marks.SpaceRows(_ => 0);
        foreach (var point in points) marks.Add(null, point, DialogRowKind.Wide);
        var scale = layout.AddSection(texts["sparkline.section.axis"]);
        scale.Add(texts["sparkline.minimum"], _minimum, editorWidth: 300);
        scale.Add(texts["sparkline.maximum"], _maximum, editorWidth: 300);
        var cells = layout.AddSection(texts["sparkline.section.cells"]);
        cells.Add(texts["sparkline.emptyCells"], _emptyCells, editorWidth: 200);
        cells.Add(null, _showHidden, DialogRowKind.Indented);
        cells.Add(null, _rightToLeft, DialogRowKind.Indented);

        _footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], () => Completed?.Invoke(this, Result), primary: true);

        _layout = layout;
        Content = layout;
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer => _footer;

    public double? PreferredWidth => _layout.SuggestedWidth;

    public IReadOnlyList<SparklinePointRow> PointRows { get; }

    public ThumbnailGallery<SparklineKind> Kinds => _kinds;

    public SparklineSample Preview => _preview;

    public RangeFieldControl Destination => _destination;

    public RangeFieldControl Dates => _dates;

    public SparklineBoundField Minimum => _minimum;

    public SparklineBoundField Maximum => _maximum;

    public SparklineDialogResult Result => new(
        _data.Text.Trim(), _destination.Text.Trim(), _kind, _style,
        _minimum.Bound == SparklineAxisBound.Group && _maximum.Bound == SparklineAxisBound.Group)
    {
        EmptyCells = EmptyCells,
        ShowHidden = _showHidden.IsChecked == true,
        RightToLeft = _rightToLeft.IsChecked == true,
        MinimumAxis = _minimum.Bound,
        MaximumAxis = _maximum.Bound,
        ManualMinimum = _minimum.Manual,
        ManualMaximum = _maximum.Manual,
        Dates = _dates.Text.Trim(),
    };

    private SparklineEmptyCells EmptyCells => _emptyCells?.SelectedIndex switch
    {
        1 => SparklineEmptyCells.Zero,
        2 => SparklineEmptyCells.Span,
        _ => SparklineEmptyCells.Gap,
    };

    private readonly SparklinePoints _example = new([3, 5, 2, 6, 4, 7], 2, 7);

    public SparklinePoints ShownPoints() => Points() is { IsEmpty: false } points ? points : _example;

    public SparklinePoints Points()
    {
        if (_read(_data.Text.Trim()) is not { } source) return SparklinePoints.Empty;
        var range = source.Range;
        var first = range.RowCount == 1 || range.ColumnCount == 1
            ? range
            : new CellRange(range.Start, new CellAddress(range.Start.Row, range.End.Column));
        var line = new Sparkline(range.Start, first, source.Sheet);
        var dates = _dates is { Text.Length: > 0 } ? _read(_dates.Text) : null;
        var group = new SparklineGroup
        {
            Id = "preview",
            Sparklines = [line],
            Kind = _kind,
            Style = _style,
            EmptyCells = EmptyCells,
            ShowHidden = _showHidden?.IsChecked == true,
            RightToLeft = _rightToLeft?.IsChecked == true,
            MinimumAxis = _minimum?.Bound == SparklineAxisBound.Custom ? SparklineAxisBound.Custom : SparklineAxisBound.Individual,
            MaximumAxis = _maximum?.Bound == SparklineAxisBound.Custom ? SparklineAxisBound.Custom : SparklineAxisBound.Individual,
            ManualMinimum = _minimum?.Manual,
            ManualMaximum = _maximum?.Manual,
            DateRange = dates?.Range,
            DateSheet = dates?.Sheet,
        };
        return _services.Data.Read(_sheet, group, line);
    }

    private SwatchStrip Strip(ITextCatalog texts, string caption, string selected, Func<string, SparklineStyle> change)
    {
        var strip = new SwatchStrip([.. Colours.Select(hex => new Swatch(hex, hex, hex))], texts, caption, selected);
        strip.Changed += (_, _) =>
        {
            if (strip.Value is { } value) Change(change(value));
        };
        return strip;
    }

    private SparklinePointRow Point(
        ITextCatalog texts, string captionKey, string colourKey, bool shown, string colour,
        Func<bool, SparklineStyle> show, Func<string, SparklineStyle> paint)
    {
        var row = new SparklinePointRow(texts[captionKey], shown, Strip(texts, texts[colourKey], colour, paint));
        row.Box.IsCheckedChanged += (_, _) => Change(show(row.Box.IsChecked == true));
        return row;
    }

    private void Change(SparklineStyle style)
    {
        _style = style;
        Refresh();
    }

    private void Refresh()
    {
        _kinds.RefreshThumbnails();
        _preview.InvalidateVisual();
    }
}
