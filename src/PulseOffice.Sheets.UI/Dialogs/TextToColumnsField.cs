using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Dialogs;

public enum TextQualifier { Double, Single, None }

public sealed record TextToColumnsChoice(
    bool Tab, bool Semicolon, bool Comma, bool Space, string Other,
    bool MergeSeparators, TextQualifier Qualifier, bool DetectNumbers)
{
    public static TextToColumnsChoice ForSample(IReadOnlyList<string> sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        bool Everywhere(char separator) => sample.Count > 0 && sample.All(line => line.Contains(separator, StringComparison.Ordinal));
        var tab = Everywhere('\t');
        var semicolon = !tab && Everywhere(';');
        var comma = !tab && !semicolon && Everywhere(',');
        return new TextToColumnsChoice(tab || !semicolon && !comma, semicolon, comma, false, string.Empty, false, TextQualifier.Double, true);
    }

    public IReadOnlyList<char> Separators()
    {
        var separators = new List<char>();
        if (Tab) separators.Add('\t');
        if (Semicolon) separators.Add(';');
        if (Comma) separators.Add(',');
        if (Space) separators.Add(' ');
        foreach (var character in Other.Where(character => !separators.Contains(character))) separators.Add(character);
        return separators;
    }

    public bool FixedWidth { get; init; }

    public IReadOnlyList<int> Breaks { get; init; } = [];

    public IReadOnlyList<SplitColumnType> ColumnTypes { get; init; } = [];

    public bool IsUsable => FixedWidth || Separators().Count > 0;

    public TextToColumnsRequest Request(CellRange range) => new(range)
    {
        FixedBreaks = FixedWidth ? Breaks : null,
        ColumnTypes = ColumnTypes,
        Separators = Separators(),
        MergeSeparators = MergeSeparators,
        Quote = Qualifier switch
        {
            TextQualifier.Double => '"',
            TextQualifier.Single => '\'',
            _ => null,
        },
        DetectNumbers = DetectNumbers,
    };
}

public sealed record TextToColumnsField(
    string Key, IReadOnlyList<string> Sample, CellRange Range, ITextToColumns Splitter)
    : CustomFormField(Key, string.Empty)
{
    public TextToColumnsChoice? Initial { get; init; }

    public bool SampleCut { get; init; }

    public Action<TextToColumnsEditor>? Attached { get; init; }

    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var editor = new TextToColumnsEditor(this, texts);
        Attached?.Invoke(editor);
        return new FormFieldEditor(editor, () => editor.Choice, Labelled: false) { Observe = touched => editor.Changed += (_, _) => touched() };
    }
}

public sealed class TextToColumnsEditor : UserControl
{
    private const int PreviewColumns = 12;

    private readonly TextToColumnsField _field;
    private readonly ITextCatalog _texts;
    private readonly CheckBox _tab;
    private readonly CheckBox _semicolon;
    private readonly CheckBox _comma;
    private readonly CheckBox _space;
    private readonly CheckBox _otherOn;
    private readonly TextBox _other;
    private readonly CheckBox _merge;
    private readonly ComboBox _qualifier;
    private readonly CheckBox _numbers;
    private readonly ComboBox _mode;
    private readonly TextBox _breaks;
    private readonly StackPanel _delimitedOptions;
    private readonly StackPanel _fixedOptions;
    private readonly List<SplitColumnType> _types = [];
    private readonly Grid _preview = new();
    private readonly TextBlock _summary;
    private IReadOnlyList<string> _sample;
    private bool _cut;

    public TextToColumnsEditor(TextToColumnsField field, ITextCatalog texts)
    {
        _field = field ?? throw new ArgumentNullException(nameof(field));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _sample = field.Sample;
        _cut = field.SampleCut;
        var initial = field.Initial ?? new TextToColumnsChoice(true, false, false, false, string.Empty, false, TextQualifier.Double, true);

        _tab = Check(texts["textToColumns.tab"], initial.Tab);
        _semicolon = Check(texts["textToColumns.semicolon"], initial.Semicolon);
        _comma = Check(texts["textToColumns.comma"], initial.Comma);
        _space = Check(texts["textToColumns.space"], initial.Space);
        _otherOn = Check(texts["textToColumns.other"], initial.Other.Length > 0);
        _other = new TextBox { VerticalAlignment = VerticalAlignment.Center, MaxLength = 4, IsEnabled = initial.Other.Length > 0, Text = initial.Other }.Sized(TextBox.WidthProperty, m => m.Scaled(64));
        _other.TextChanged += (_, _) => Update();
        _otherOn.IsCheckedChanged += (_, _) =>
        {
            _other.IsEnabled = _otherOn.IsChecked == true;
            Update();
        };

        _merge = Check(texts["tools.mergeSeparators"], initial.MergeSeparators);
        _numbers = Check(texts["tools.detectNumbers"], initial.DetectNumbers);
        _qualifier = new ComboBox
        {
            ItemsSource = new[] { "\"", "'", texts["textToColumns.qualifier.none"] },
            SelectedIndex = (int)initial.Qualifier,
        }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(96));
        _qualifier.SelectionChanged += (_, _) => Update();

        _types.AddRange(initial.ColumnTypes);
        _mode = new ComboBox
        {
            ItemsSource = new[] { texts["textToColumns.mode.delimited"], texts["textToColumns.mode.fixed"] },
            SelectedIndex = initial.FixedWidth ? 1 : 0,
        }.Sized(ComboBox.MinWidthProperty, m => m.Scaled(160));
        Avalonia.Automation.AutomationProperties.SetName(_mode, texts["textToColumns.mode"]);
        _breaks = new TextBox
        {
            Text = string.Join(", ", initial.Breaks),
            PlaceholderText = texts["textToColumns.breaks.placeholder"],
        }.Sized(TextBox.MinWidthProperty, m => m.Scaled(160));
        Avalonia.Automation.AutomationProperties.SetName(_breaks, texts["textToColumns.breaks"]);
        _breaks.TextChanged += (_, _) => Update();

        _summary = new TextBlock().Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var separators = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var box in new[] { _tab, _semicolon, _comma, _space }) separators.Children.Add(box);
        separators.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { _otherOn, _other },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall));

        var qualifierRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new TextBlock { Text = texts["textToColumns.qualifier"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize),
                _qualifier,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var options = new WrapPanel { Orientation = Orientation.Horizontal };
        options.Children.Add(_merge);
        options.Children.Add(_numbers);

        var preview = new Border
        {
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = new ScrollViewer
            {
                MaxHeight = 220,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = _preview,
            },
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BorderBrushProperty, Palette.Keys.Border)
         .Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        _delimitedOptions = new StackPanel
        {
            Children = { Caption(texts["tools.separators"]), separators, qualifierRow },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _fixedOptions = new StackPanel
        {
            Children = { Caption(texts["textToColumns.breaks"]), _breaks },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _mode.SelectionChanged += (_, _) => Update();

        Content = new StackPanel
        {
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        new TextBlock { Text = texts["textToColumns.mode"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize),
                        _mode,
                    },
                }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
                _delimitedOptions,
                _fixedOptions,
                options,
                Caption(texts["textToColumns.preview"]),
                preview,
                _summary,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        Update();
    }

    public TextToColumnsChoice Choice => new(
        _tab.IsChecked == true,
        _semicolon.IsChecked == true,
        _comma.IsChecked == true,
        _space.IsChecked == true,
        _otherOn.IsChecked == true ? _other.Text ?? string.Empty : string.Empty,
        _merge.IsChecked == true,
        (TextQualifier)Math.Max(_qualifier.SelectedIndex, 0),
        _numbers.IsChecked == true)
    {
        FixedWidth = _mode.SelectedIndex == 1,
        Breaks = Breaks(),
        ColumnTypes = [.. _types],
    };

    public ComboBox Mode => _mode;

    public TextBox BreaksBox => _breaks;

    public IReadOnlyList<ComboBox> TypeBoxes => [.. _preview.Children.OfType<ComboBox>()];

    private readonly PulseOffice.Foundation.Text.ListText _lists = new();

    private IReadOnlyList<int> Breaks() =>
        [.. _lists.Words(_breaks.Text)
            .Select(part => int.TryParse(part, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var position) ? position : 0)
            .Where(position => position > 0).Distinct().Order()];

    public void Resample(IReadOnlyList<string> sample, bool cut = false)
    {
        _sample = sample ?? throw new ArgumentNullException(nameof(sample));
        _cut = cut;
        Update();
    }

    private CheckBox Check(string label, bool value)
    {
        var box = new CheckBox
        {
            Content = label,
            IsChecked = value,
        }
            .Sized(CheckBox.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0))
            .Sized(CheckBox.FontSizeProperty, m => m.FontSize);
        box.IsCheckedChanged += (_, _) => Update();
        return box;
    }

    private TextBlock Caption(string text) => new TextBlock
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    public event EventHandler? Changed;

    private void Update()
    {
        if (_preview is null || _summary is null || _qualifier is null || _numbers is null || _mode is null || _breaks is null
            || _delimitedOptions is null || _fixedOptions is null) return;
        Changed?.Invoke(this, EventArgs.Empty);

        _delimitedOptions.IsVisible = _mode.SelectedIndex == 0;
        _fixedOptions.IsVisible = _mode.SelectedIndex == 1;
        var request = Choice.Request(_field.Range) with { ColumnTypes = [] };
        var rows = _sample.Select(line => _field.Splitter.Split(line, request)).ToList();
        var widest = rows.Count == 0 ? 0 : rows.Max(row => row.Count);
        var width = Math.Min(PreviewColumns, widest);

        _preview.Children.Clear();
        _preview.ColumnDefinitions.Clear();
        _preview.RowDefinitions.Clear();

        for (var column = 0; column < width; column++) _preview.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        for (var row = 0; row <= rows.Count + 1; row++) _preview.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        for (var column = 0; column < width; column++)
        {
            Cell(CellAddress.ColumnName(_field.Range.Start.Column + column), 0, column, header: true);
            _preview.Children.Add(TypeBox(column));
        }

        for (var row = 0; row < rows.Count; row++)
            for (var column = 0; column < Math.Min(width, rows[row].Count); column++)
                Cell(rows[row][column], row + 2, column, header: false);

        _summary.Text = Summary(rows.Count, widest);
    }

    private string Summary(int rows, int widest)
    {
        if (rows == 0) return _texts["textToColumns.noText"];
        var room = CellAddress.MaxColumns - _field.Range.Start.Column;
        if (widest > room) return _texts.Format("textToColumns.columns.tooMany", widest, room);
        return _texts.Format(_cut ? "textToColumns.columns.atLeast" : "textToColumns.columns", widest);
    }

    private ComboBox TypeBox(int column)
    {
        while (_types.Count <= column) _types.Add(SplitColumnType.General);
        var box = new ComboBox
        {
            ItemsSource = Enum.GetValues<SplitColumnType>().Select(type => _texts["textToColumns.type." + type.ToString().ToLowerInvariant()]).ToList(),
            SelectedIndex = (int)_types[column],
            HorizontalAlignment = HorizontalAlignment.Stretch,
        }.Sized(ComboBox.FontSizeProperty, m => m.FontSizeSmall);
        Avalonia.Automation.AutomationProperties.SetName(box, _texts.Format("textToColumns.type.column", CellAddress.ColumnName(_field.Range.Start.Column + column)));
        box.SelectionChanged += (_, _) =>
        {
            _types[column] = (SplitColumnType)Math.Max(box.SelectedIndex, 0);
            Changed?.Invoke(this, EventArgs.Empty);
        };
        Grid.SetRow(box, 1);
        Grid.SetColumn(box, column);
        return box;
    }

    private void Cell(string text, int row, int column, bool header)
    {
        var block = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 1),
            Child = new TextBlock
            {
                Text = text,
                FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
            }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(200)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 0.5),
        }.Sized(Border.MinWidthProperty, m => m.Scaled(56)).Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, 2)).Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        if (header) block.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised);

        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        _preview.Children.Add(block);
    }
}
