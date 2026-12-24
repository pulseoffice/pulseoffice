using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Document.Borders;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Borders;
using PulseOffice.UI.Controls.Fills;
using PulseOffice.UI.Controls.TextFormat;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;
using PulseOffice.Sheets.UI.CellFormat;

namespace PulseOffice.Sheets.UI;

public enum FormatCellsTab { Numbers, Font, Alignment, AsianTypography, Borders, Background, Protection }

public sealed record FormatCellsResult(CellStyle Style, BorderFrame BordersBefore, BorderFrame BordersAfter);

public sealed class FormatCellsView
{
    private readonly CellStyle _original;
    private readonly NumberFormatCatalog _numbers;
    private readonly ITextCatalog _texts;

    private const double FontSampleWidth = 240;
    private const double FontSampleHeight = 120;

    private CellStyle _style;

    private readonly FormatCellsServices _services;
    private readonly ICellBorderFrames _frames;
    private readonly IBorderFrameResolver _resolver;
    private readonly Values.CellValue _cellValue;
    private readonly string _cellName;
    private NumberFormatPage? _numberPage;

    private readonly PulseOffice.UI.Controls.Fonts.IFontPickerFactory _fonts;

    private readonly IBorderEditors _borders;
    private readonly IFillEditors _fills;
    private readonly BorderFrameScope _scope;
    private BorderEditor? _borderEditor;

    public FormatCellsView(
        CellStyle style, NumberFormatCatalog numbers, ITextCatalog texts, PulseOffice.UI.Controls.Fonts.IFontPickerFactory fonts,
        IBorderEditors borders, IFillEditors fills, ICellBorderFrames frames, bool rows, bool columns,
        FormatCellsServices services, Values.CellValue cellValue, string cellName, IBorderFrameResolver resolver)
    {
        _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _cellValue = cellValue;
        _cellName = cellName ?? string.Empty;
        _borders = borders ?? throw new ArgumentNullException(nameof(borders));
        _fills = fills ?? throw new ArgumentNullException(nameof(fills));
        ArgumentNullException.ThrowIfNull(frames);
        _scope = frames.Scope(rows, columns);
        InitialFrame = frames.Frame(style.Borders, rows, columns);
        _fonts = fonts ?? throw new ArgumentNullException(nameof(fonts));
        _original = style ?? throw new ArgumentNullException(nameof(style));
        _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _style = style;
    }

    private readonly List<CellAlignmentPreview> _previews = [];

    public IReadOnlyList<CellAlignmentPreview> Previews => _previews;

    public TabbedDialogView Build(FormatCellsTab initial = FormatCellsTab.Numbers)
    {
        var view = new TabbedDialogView(
            [
                new DialogTab(_texts["format.tab.numbers"], Numbers),
                new DialogTab(_texts["format.tab.font"], Font),
                new DialogTab(_texts["format.tab.alignment"], Alignment),
                new DialogTab(_texts["format.tab.asian"], AsianTypography),
                new DialogTab(_texts["format.tab.borders"], () => WithPreview(Borders())),
                new DialogTab(_texts["format.tab.background"], () => WithPreview(Background())),
                new DialogTab(_texts["format.tab.protection"], () => WithPreview(Protection())),
            ],
            () => Collect(),
            _texts,
            initialTab: (int)initial);
        view.AddHandler(Avalonia.Input.InputElement.PointerReleasedEvent, (_, _) => RefreshPreviews(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        view.AddHandler(Avalonia.Input.InputElement.KeyUpEvent, (_, _) => RefreshPreviews(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        view.AddHandler(Avalonia.Input.InputElement.LostFocusEvent, (_, _) => RefreshPreviews(), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        RefreshPreviews();
        return view;
    }

    public void RefreshPreviews()
    {
        var style = PreviewStyle();
        var sample = PreviewSample();
        foreach (var preview in _previews)
        {
            preview.Sample = sample.Text;
            preview.SampleIsNumber = sample.IsNumber;
            preview.Show(style);
        }
    }

    private CellStyle PreviewStyle()
    {
        var style = _style;
        if (_borderEditor is not null && Frame != InitialFrame)
            style = style with { Borders = _frames.Apply(style.Borders, _resolver.Resolve(InitialFrame, Frame, _resolver.Place(0, 0, 0, 0, 0, 0))) };
        return style;
    }

    private (string Text, bool IsNumber) PreviewSample()
    {
        if (_numberPage is { } page && page.Render(page.Code) is { Valid: true, Text.Length: > 0 } formatted) return (formatted.Text, formatted.IsNumber);
        return (_cellValue.Kind == Values.ValueKind.Text && _cellValue.AsText() is { Length: > 0 } text ? text : _texts["format.sample.text"], false);
    }

    private Control WithPreview(Control content)
    {
        var preview = new CellAlignmentPreview(_texts["format.sample.text"]) { VerticalAlignment = VerticalAlignment.Top }.Sized(CellAlignmentPreview.HeightProperty, m => m.Scaled(150)).Sized(CellAlignmentPreview.WidthProperty, m => m.Scaled(200));
        Avalonia.Automation.AutomationProperties.SetName(preview, _texts["format.preview"]);
        _previews.Add(preview);
        var frame = new Border
        {
            Child = preview,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
         .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingLarge);
        grid.Children.Add(content);
        Grid.SetColumn(frame, 1);
        grid.Children.Add(frame);
        return grid;
    }

    public BorderFrame InitialFrame { get; }

    public BorderFrame Frame => _borderEditor?.Frame ?? InitialFrame;

    private FormatCellsResult Collect()
    {
        var code = _numberPage?.Code;

        var style = !string.IsNullOrWhiteSpace(code) && code != _numbers.CodeOf(_style.NumberFormatId)
            ? _style with { NumberFormatId = _numbers.Register(code) }
            : _style;
        return new FormatCellsResult(style, InitialFrame, Frame);
    }

    private Control Numbers()
    {
        _numberPage = new NumberFormatPage(_numbers.CodeOf(_style.NumberFormatId), _numbers, _cellValue, _cellName, _services, _texts);
        return _numberPage;
    }

    private Control Font()
    {
        var request = _services.CellCharacters.Request(_style.Font, PreviewSample().Text);
        var tabs = _services.Characters.Tabs(request);
        var panel = new FormPromptView(tabs[0].Explanation, [.. tabs.SelectMany(tab => tab.Fields)], _texts) { ShowButtons = false };
        var sample = new CharacterSampleView(new CellFontSampleLayout(_services.Samples)).Sized(CharacterSampleView.HeightProperty, m => m.Scaled(FontSampleHeight)).Sized(CharacterSampleView.WidthProperty, m => m.Scaled(FontSampleWidth));
        sample.Show(request.Current, request.Sample);
        panel.Preview = sample;
        panel.ValuesChanged += (_, _) =>
        {
            var state = _services.Characters.Read(request, panel.Values);
            _style = _style with { Font = _services.CellCharacters.Apply(_style.Font, state) };
            sample.Show(state, request.Sample);
        };
        return panel;
    }

    private Control Alignment()
    {
        var sample = _cellValue.Kind == Values.ValueKind.Text && _cellValue.AsText() is { Length: > 0 and <= 24 } text ? text : _texts["format.sample.text"];
        var page = new CellAlignmentPage(_style, sample, _services, _texts);
        page.StyleChanged += (_, aligned) => _style = _style with
        {
            Horizontal = aligned.Horizontal,
            Vertical = aligned.Vertical,
            Indent = aligned.Indent,
            RotationDegrees = aligned.RotationDegrees,
            WrapText = aligned.WrapText,
            Direction = aligned.Direction,
        };
        return page;
    }

    private Control Borders()
    {
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        layout.Children.Add(Label(_texts[_scope.IsRange ? "format.borders.rangeExplanation" : "format.borders.explanation"]));
        _borderEditor = _borders.Create(_scope, InitialFrame);
        layout.Children.Add(_borderEditor);
        return layout;
    }

    private Control Background()
    {
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        layout.Children.Add(Label(_texts["format.background.explanation"]));
        var initial = _style.BackgroundHex is { Length: > 0 } hex
            ? new ShapeFill { Kind = ShapeFillKind.Solid, ColorHex = hex }
            : ShapeFill.None;
        var editor = _fills.Create(initial, new FillEditorOptions([FillPage.None, FillPage.Solid]) { ShowTransparency = false, ShowPreview = false, Segmented = true });
        editor.FillChanged += (_, fill) =>
        {
            _style = _style with { BackgroundHex = fill.Kind == ShapeFillKind.None ? null : fill.ColorHex };
            RefreshPreviews();
        };
        layout.Children.Add(editor);
        return layout;
    }

    private Control Protection()
    {
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        layout.Children.Add(Label(_texts["format.protection.explanation"]));

        layout.Children.Add(Toggle(_texts["format.protection.locked"], _style.Locked,
            value => _style = _style with { Locked = value }));

        layout.Children.Add(Toggle(_texts["format.protection.hideFormula"], _style.HideFormula,
            value => _style = _style with { HideFormula = value }));

        layout.Children.Add(Toggle(_texts["format.protection.hideAll"], _style.HideAll,
            value => _style = _style with { HideAll = value }));

        layout.Children.Add(Toggle(_texts["format.protection.hideWhenPrinting"], _style.HideWhenPrinting,
            value => _style = _style with { HideWhenPrinting = value }));

        return layout;
    }

    private Control AsianTypography()
    {
        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        layout.Children.Add(Label(_texts["format.asian.explanation"]));

        layout.Children.Add(Toggle(_texts["format.asian.forbiddenRules"], _style.Asian.ForbiddenRules,
            value => _style = _style with { Asian = _style.Asian with { ForbiddenRules = value } }));

        layout.Children.Add(Toggle(_texts["format.asian.hangingPunctuation"], _style.Asian.HangingPunctuation,
            value => _style = _style with { Asian = _style.Asian with { HangingPunctuation = value } }));

        layout.Children.Add(Toggle(_texts["format.asian.spacing"], _style.Asian.AsianSpacing,
            value => _style = _style with { Asian = _style.Asian with { AsianSpacing = value } }));

        return layout;
    }

    private TextBlock Label(string caption) =>
        new TextBlock
        {
            Text = caption,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private static CheckBox Toggle(string caption, bool value, Action<bool> write)
    {
        var box = new CheckBox { Content = caption, IsChecked = value };
        box.IsCheckedChanged += (_, _) => write(box.IsChecked ?? false);
        return box;
    }
}
