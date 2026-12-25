using PulseOffice.Foundation.Text;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record SymbolChoice(string Glyph, string? Font);

public sealed class SymbolPickerView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly SearchFolding _folding = new();

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    private static readonly (string Key, (int Start, int End)[] Ranges)[] Categories =
    [
        ("symbol.group.punctuation", [(0x2010, 0x2027), (0x2030, 0x205E), (0x00A1, 0x00BF)]),
        ("symbol.group.currency", [(0x0024, 0x0024), (0x00A2, 0x00A5), (0x20A0, 0x20BF)]),
        ("symbol.group.math", [(0x2200, 0x22FF), (0x2A00, 0x2AFF), (0x27C0, 0x27EF)]),
        ("symbol.group.arrows", [(0x2190, 0x21FF), (0x2794, 0x27BE)]),
        ("symbol.group.shapes", [(0x25A0, 0x25FF), (0x2B00, 0x2BFF)]),
        ("symbol.group.symbols", [(0x2600, 0x26FF), (0x2700, 0x27BF), (0x2300, 0x23FF)]),
        ("symbol.group.greek", [(0x0370, 0x03FF)]),
        ("symbol.group.latin", [(0x00C0, 0x024F), (0x1E00, 0x1EFF)]),
        ("symbol.group.numbers", [(0x00BC, 0x00BE), (0x2070, 0x209F), (0x2150, 0x218F)]),
        ("symbol.group.emoji", [(0x1F300, 0x1F5FF), (0x1F600, 0x1F64F), (0x1F680, 0x1F6FF), (0x1F900, 0x1F9FF)]),
    ];

    private const double GridWidth = 840;
    private const double GridHeight = 300;
    private const int Limit = 700;

    private readonly WrapPanel _grid;
    private readonly WrapPanel _recent;
    private readonly TextBlock _code;
    private readonly ComboBox _subset;
    private readonly TextBox _search;
    private readonly ITextCatalog _texts;
    private readonly ISymbolRecents? _recents;

    private readonly Fonts.FontPicker? _font;

    public string? Font => _font?.Family is { Length: > 0 } family ? family : null;

    public SymbolPickerView(ITextCatalog texts, ISymbolRecents? recents = null, Fonts.IFontPickerFactory? fonts = null)
    {
        ArgumentNullException.ThrowIfNull(texts);

        _texts = texts;
        _recents = recents;

        _grid = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left }.Sized(WrapPanel.MaxWidthProperty, m => m.Scaled(GridWidth));
        _recent = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left }.Sized(WrapPanel.MaxWidthProperty, m => m.Scaled(GridWidth));
        _code = new TextBlock().Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Sized(TextBlock.MinHeightProperty, m => m.FontSizeSmall * 1.5).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _search = new TextBox { PlaceholderText = texts["symbol.search"] }.Sized(TextBox.MinWidthProperty, m => m.Scaled(260));
        AutomationProperties.SetName(_search, texts["symbol.search"]);
        _subset = new ComboBox { ItemsSource = Categories.Select(category => texts[category.Key]).ToList(), SelectedIndex = 0, VerticalAlignment = VerticalAlignment.Stretch }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(200));
        AutomationProperties.SetName(_subset, texts["symbol.subset"]);
        _subset.SelectionChanged += (_, _) =>
        {
            if (_subset.SelectedIndex >= 0 && _search.Text is not { Length: > 0 }) ShowCategory(Categories[_subset.SelectedIndex].Ranges);
        };
        _search.TextChanged += (_, _) => Search(_search.Text ?? string.Empty);
        if (fonts is not null)
        {
            _font = fonts.Create(string.Empty);
            _font.Sized(Avalonia.Layout.Layoutable.MinWidthProperty, m => m.Scaled(200));
            AutomationProperties.SetName(_font, texts["symbol.font"]);
            _font.FamilyChanged += (_, _) => Refont();
        }

        ShowCategory(Categories[0].Ranges);
        ShowRecent();

        var scroll = new ScrollViewer
        {
            Content = _grid,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        }.Sized(ScrollViewer.MaxWidthProperty, m => m.Scaled(GridWidth + 24)).Sized(ScrollViewer.MaxHeightProperty, m => m.Scaled(GridHeight));

        Content = new Panels.FlexibleStack(scroll, m => m.Scaled(GridHeight))
        {
            Children =
            {
                new TextBlock
                {
                    Text = texts["symbol.explanation"],
                    TextWrapping = TextWrapping.Wrap,
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                new WrapPanel
                {
                    Children =
                    {
                        _search,
                        new TextBlock { Text = texts["symbol.subset"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                        _subset,
                        new TextBlock { Text = texts["symbol.font"], VerticalAlignment = VerticalAlignment.Center, IsVisible = _font is not null }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                        (Control?)_font ?? new Panel(),
                    },
                }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingMedium).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall),
                new TextBlock { Text = texts["symbol.recent"], IsVisible = _recent.Children.Count > 0 }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall),
                _recent,
                scroll,
                _code,
            },
        }.Sized(Panels.FlexibleStack.SpacingProperty, m => m.SpacingSmall);

        Footer = new DialogFooter().WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null));
    }

    public IReadOnlyList<string> Shown => [.. _grid.Children.OfType<Button>().Select(button => (string)button.Tag!)];

    public void Search(string query)
    {
        var text = query.Trim();
        if (text.Length == 0)
        {
            ShowCategory(Categories[Math.Max(0, _subset.SelectedIndex)].Ranges);
            return;
        }
        _grid.Children.Clear();
        var hex = text.StartsWith("U+", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
        if (hex.Length >= 2 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) && code is >= 0x20 and <= 0x10FFFF && !(code is >= 0xD800 and <= 0xDFFF) && IsPrintable(code))
            _grid.Children.Add(Cell(char.ConvertFromUtf32(code)));
        if (new StringInfo(text).LengthInTextElements == 1 && !_grid.Children.OfType<Button>().Any(button => (string)button.Tag! == text))
            _grid.Children.Add(Cell(text));
        var wanted = _folding.Query(text);
        foreach (var category in Categories.Where(category => wanted.Finds(_texts[category.Key])))
            Fill(category.Ranges);
    }

    private void ShowRecent()
    {
        _recent.Children.Clear();
        foreach (var glyph in _recents?.All ?? []) _recent.Children.Add(Cell(glyph));
    }

    private void ShowCategory((int Start, int End)[] ranges)
    {
        _grid.Children.Clear();
        Fill(ranges);
    }

    private void Fill((int Start, int End)[] ranges)
    {
        foreach (var (start, end) in ranges)
        {
            for (var code = start; code <= end && _grid.Children.Count < Limit; code++)
            {
                if (!IsPrintable(code)) continue;
                _grid.Children.Add(Cell(char.ConvertFromUtf32(code)));
            }
        }
    }

    private static bool IsPrintable(int code)
    {
        if (code is 0x00AD or 0x2028 or 0x2029) return false;

        var category = CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(code), 0);
        return category is not (UnicodeCategory.Control or UnicodeCategory.Format
            or UnicodeCategory.Surrogate or UnicodeCategory.PrivateUse
            or UnicodeCategory.OtherNotAssigned or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator or UnicodeCategory.SpaceSeparator);
    }

    public void Choose(string glyph)
    {
        _recents?.Remember(glyph);
        Completed?.Invoke(this, new SymbolChoice(glyph, Font));
    }

    private void Refont()
    {
        foreach (var text in _grid.Children.Concat(_recent.Children).OfType<Button>().Select(cell => cell.Content).OfType<TextBlock>())
            ApplyFont(text);
    }

    private void ApplyFont(TextBlock text)
    {
        if (Font is { } family) text.FontFamily = new FontFamily(family);
        else text.ClearValue(TextBlock.FontFamilyProperty);
    }

    private Button Cell(string glyph)
    {
        var cell = new Button
        {
            Content = new TextBlock
            {
                Text = glyph,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSize * 1.35),
            Padding = new Thickness(0),
            Margin = new Thickness(2),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Sized(Button.HeightProperty, m => m.Scaled(40)).Sized(Button.WidthProperty, m => m.Scaled(40)).Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        ApplyFont((TextBlock)cell.Content!);
        var name = "U+" + char.ConvertToUtf32(glyph, 0).ToString("X4", CultureInfo.InvariantCulture);
        cell.Tag = glyph;
        ToolTip.SetTip(cell, name);
        AutomationProperties.SetName(cell, glyph + " " + name);
        cell.PointerEntered += (_, _) => _code.Text = glyph + "  " + name;
        cell.GotFocus += (_, _) => _code.Text = glyph + "  " + name;
        cell.Click += (_, _) => Choose(glyph);
        return cell;
    }
}
