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

public sealed record OutlineBodyLine(int Start, int Content);

public sealed class OutlineBodies
{
    private readonly OutlineIndent _indent = new();

    public IReadOnlyList<OutlineBodyLine> Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bodies = new List<OutlineBodyLine>();
        var start = 0;
        foreach (var line in text.Split('\n'))
        {
            var indent = _indent.Of(line).Length;
            if (indent > 0 && line.TrimEnd('\r').Length > indent) bodies.Add(new OutlineBodyLine(start, start + indent));
            start += line.Length + 1;
        }
        return bodies;
    }
}

public sealed class OutlineIndent
{
    private const string BodyIndent = "    ";

    public string Of(string line)
    {
        var at = 0;
        while (at < line.Length)
        {
            if (line[at] == '\t') at++;
            else if (string.CompareOrdinal(line, at, BodyIndent, 0, BodyIndent.Length) == 0) at += BodyIndent.Length;
            else break;
        }
        return line[..at];
    }
}

public sealed class OutlineLineBreak
{
    private readonly OutlineIndent _indent = new();

    public (string Text, int Caret) Break(string text, int caret, int selectionStart, int selectionEnd)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (from, to) = (Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length), Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length));
        if (from == to) from = to = Math.Clamp(caret, 0, text.Length);
        var lineStart = text.LastIndexOf('\n', Math.Max(0, from - 1)) is var found && found >= 0 && from > 0 ? found + 1 : 0;
        var inserted = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var indent = _indent.Of(text[lineStart..from]);
        var broken = text[..from] + inserted + indent + text[to..];
        return (broken, from + inserted.Length + indent.Length);
    }
}

public sealed class OutlineLevelShift
{
    private const string BodyIndent = "    ";

    public (string Text, int Start, int End) Shift(string text, int selectionStart, int selectionEnd, bool demote)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (from, to) = (Math.Clamp(Math.Min(selectionStart, selectionEnd), 0, text.Length), Math.Clamp(Math.Max(selectionStart, selectionEnd), 0, text.Length));
        var first = from > 0 && text.LastIndexOf('\n', from - 1) is var before && before >= 0 ? before + 1 : 0;
        var last = to > from && to > 0 && text[to - 1] == '\n' ? to - 1 : to;
        var lineEnd = text.IndexOf('\n', last) is var after && after >= 0 ? after : text.Length;
        var lines = text[first..lineEnd].Split('\n');
        var (start, end) = (from, to);
        var offset = first;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var delta = 0;
            if (demote)
            {
                lines[index] = "\t" + line;
                delta = 1;
            }
            else if (line.StartsWith('\t'))
            {
                lines[index] = line[1..];
                delta = -1;
            }
            else if (line.StartsWith(BodyIndent, StringComparison.Ordinal))
            {
                lines[index] = line[BodyIndent.Length..];
                delta = -BodyIndent.Length;
            }
            if (start >= offset) start = Math.Max(offset, start + delta);
            if (end >= offset) end = Math.Max(offset, end + delta);
            offset += lines[index].Length + 1;
        }
        return (text[..first] + string.Join('\n', lines) + text[lineEnd..], start, end);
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
    private readonly OutlineBodies _bodies = new();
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
        var bullet = new FormattedText("\u2022", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(_text.FontFamily), _text.FontSize, ink);
        foreach (var body in _bodies.Of(_text.Text ?? string.Empty))
        {
            var area = layout.HitTestTextPosition(body.Content);
            context.DrawText(bullet, new Point(_text.Bounds.X + area.X - bullet.Width * 2, _text.Bounds.Y + area.Y + (area.Height - bullet.Height) / 2));
        }
    }
}

public sealed class DeckOutlineEditor : TextBox
{
    private const double Gutter = 44;

    private const double ReadableWidth = 820;

    private readonly OutlineLineBreak _lineBreak = new();

    private readonly OutlineLevelShift _levels = new();

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnKeyDown(Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter && e.KeyModifiers == Avalonia.Input.KeyModifiers.None && !IsReadOnly)
        {
            var (text, caret) = _lineBreak.Break(Text ?? string.Empty, CaretIndex, SelectionStart, SelectionEnd);
            Text = text;
            SelectionStart = SelectionEnd = CaretIndex = caret;
            e.Handled = true;
            return;
        }
        if (e.Key == Avalonia.Input.Key.Tab && e.KeyModifiers is Avalonia.Input.KeyModifiers.None or Avalonia.Input.KeyModifiers.Shift && !IsReadOnly)
        {
            var (text, start, end) = _levels.Shift(Text ?? string.Empty, SelectionStart, SelectionEnd, e.KeyModifiers == Avalonia.Input.KeyModifiers.None);
            Text = text;
            SelectionStart = start;
            SelectionEnd = end;
            CaretIndex = end;
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    public DeckOutlineEditor(string name)
    {
        this.KeepsLeftToRight();
        AcceptsReturn = true;
        AcceptsTab = true;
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
