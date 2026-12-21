using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed record OutlineTitleLine(int Start, int Length, int Number);

public sealed class OutlineTitles
{
    private const string BodyIndent = "    ";

    public IReadOnlyList<OutlineTitleLine> Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var titles = new List<OutlineTitleLine>();
        var start = 0;
        foreach (var line in text.Split('\n'))
        {
            if (!line.StartsWith('\t') && !line.StartsWith(BodyIndent, StringComparison.Ordinal))
                titles.Add(new OutlineTitleLine(start, line.TrimEnd('\r').Length, titles.Count + 1));
            start += line.Length + 1;
        }
        return titles;
    }
}

public sealed class OutlineTextPresenter : TextPresenter
{
    private const double TitleScale = 1.15;

    private readonly OutlineTitles _titles = new();
    private double _width = double.PositiveInfinity;

    public IReadOnlyList<OutlineTitleLine> Titles { get; private set; } = [];

    protected override Size MeasureOverride(Size availableSize)
    {
        _width = availableSize.Width;
        return base.MeasureOverride(availableSize);
    }

    protected override TextLayout CreateTextLayout()
    {
        var text = Text ?? string.Empty;
        if (PreeditText is { Length: > 0 } preedit) text = text.Insert(Math.Clamp(CaretIndex, 0, text.Length), preedit);
        var titles = _titles.Of(text);
        Titles = titles;
        var strong = new GenericTextRunProperties(new Typeface(FontFamily, FontStyle.Normal, FontWeight.SemiBold), FontSize * TitleScale, foregroundBrush: Foreground);
        return new TextLayout(
            text, new Typeface(FontFamily, FontStyle, FontWeight), FontSize, Foreground, TextAlignment, TextWrapping,
            maxWidth: double.IsFinite(_width) && _width > 0 ? _width : double.PositiveInfinity,
            lineHeight: FontSize * 1.7,
            textStyleOverrides: [.. titles.Where(title => title.Length > 0).Select(title => new ValueSpan<TextRunProperties>(title.Start, title.Length, strong))]);
    }
}

public sealed class OutlineSlideMarks : Control
{
    private readonly OutlineTextPresenter _text;
    private readonly double _gutter;

    public OutlineSlideMarks(OutlineTextPresenter text, double gutter)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        _gutter = gutter;
        IsHitTestVisible = false;
        _text.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextPresenter.TextProperty || e.Property == BoundsProperty || e.Property == TextPresenter.PreeditTextProperty) InvalidateVisual();
        };
    }

    public override void Render(DrawingContext context)
    {
        var ink = this.FindResource(Palette.Keys.TextSecondary) as IBrush ?? Brushes.Transparent;
        var rule = new Pen(this.FindResource(Palette.Keys.Border) as IBrush ?? Brushes.Transparent, 1);
        var typeface = new Typeface(_text.FontFamily, weight: FontWeight.SemiBold);
        var layout = _text.TextLayout;
        foreach (var title in _text.Titles)
        {
            var area = layout.HitTestTextPosition(title.Start);
            var top = _text.Bounds.Y + area.Y;
            if (title.Number > 1) context.DrawLine(rule, new Point(0, Math.Round(top) + 0.5), new Point(Bounds.Width, Math.Round(top) + 0.5));
            var number = new FormattedText(title.Number.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, _text.FontSize, ink);
            context.DrawText(number, new Point(_gutter - number.Width, top + (area.Height - number.Height) / 2));
        }
    }
}

public sealed class DeckOutlineEditor : TextBox
{
    private const double Gutter = 44;

    private const double ReadableWidth = 820;

    protected override Type StyleKeyOverride => typeof(TextBox);

    public DeckOutlineEditor(string name)
    {
        AcceptsReturn = true;
        TextWrapping = TextWrapping.Wrap;
        this.Sized(DeckOutlineEditor.FontSizeProperty, m => m.FontSize + 1);
        MaxWidth = ReadableWidth;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Top;
        BorderThickness = new Thickness(1);
        this.Sized(DeckOutlineEditor.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        this.Sized(DeckOutlineEditor.PaddingProperty, m => new Thickness(0, m.SpacingSmall, m.SpacingLarge, m.SpacingLarge));
        Template = new FuncControlTemplate<DeckOutlineEditor>((box, scope) => box.Face(scope));
        Avalonia.Automation.AutomationProperties.SetName(this, name);
        this.Themed(BackgroundProperty, Palette.Keys.Surface);
        this.Themed(BorderBrushProperty, Palette.Keys.Border);
    }

    private Border Face(INameScope scope)
    {
        var presenter = new OutlineTextPresenter
        {
            Name = "PART_TextPresenter",
            Margin = new Thickness(Gutter + 16, 0, 0, 0),
            [!TextPresenter.CaretIndexProperty] = this[!CaretIndexProperty],
            [!TextPresenter.SelectionStartProperty] = this[!SelectionStartProperty],
            [!TextPresenter.SelectionEndProperty] = this[!SelectionEndProperty],
            [!TextPresenter.TextWrappingProperty] = this[!TextWrappingProperty],
            [!TextPresenter.SelectionBrushProperty] = this[!SelectionBrushProperty],
            [!TextPresenter.CaretBrushProperty] = this[!CaretBrushProperty],
            [!!TextPresenter.TextProperty] = this[!!TextProperty],
        }.RegisterInNameScope(scope);
        var scroll = new ScrollViewer
        {
            Name = "PART_ScrollViewer",
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Panel { [!MarginProperty] = this[!PaddingProperty], Children = { new OutlineSlideMarks(presenter, Gutter), presenter } },
        }.RegisterInNameScope(scope);
        return new Border
        {
            Name = "PART_BorderElement",
            ClipToBounds = true,
            [!Border.BackgroundProperty] = this[!BackgroundProperty],
            [!Border.BorderBrushProperty] = this[!BorderBrushProperty],
            [!Border.BorderThicknessProperty] = this[!BorderThicknessProperty],
            [!Border.CornerRadiusProperty] = this[!CornerRadiusProperty],
            Child = scroll,
        }.RegisterInNameScope(scope);
    }
}
