using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Search;

public sealed class FindChoicesGrid : Expander
{
    private readonly List<(FindChoice Choice, ComboBox Box)> _choices = [];
    private readonly ITextCatalog _texts;
    private readonly DesignTokens.Metrics _metrics;

    public FindChoicesGrid(ITextCatalog texts, DesignTokens.Metrics metrics)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _metrics = metrics;
        Header = texts["find.format.title"];
        HorizontalAlignment = HorizontalAlignment.Stretch;
        IsVisible = false;
    }

    public event EventHandler? Changed;

    public bool HasChoices => _choices.Count > 0;

    public bool ReplacementVisible { get; set; }

    public void Rebuild(IReadOnlyList<FindChoice> choices, bool readOnly)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var selected = _choices.ToDictionary(pair => pair.Choice.Key, pair => pair.Box.SelectedIndex, StringComparer.Ordinal);
        _choices.Clear();
        foreach (var choice in choices.Where(choice => ReplacementVisible || !choice.ForReplacement))
        {
            var box = new ComboBox
            {
                ItemsSource = choice.Values.Select(value => value.Label).ToList(),
                SelectedIndex = selected.TryGetValue(choice.Key, out var index) && index < choice.Values.Count ? index : 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinWidth = 0,
                ItemTemplate = new PulseOffice.UI.Controls.Text.FittedTextTemplates().Trimmed,
                IsEnabled = !choice.ForReplacement || !readOnly,
            };
            Avalonia.Automation.AutomationProperties.SetName(box, _texts[choice.LabelKey]);
            box.SelectionChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            _choices.Add((choice, box));
        }
        Content = _choices.Count > 0 ? Layout() : null;
        IsVisible = _choices.Count > 0;
    }

    public IReadOnlyDictionary<string, string> Values() => _choices.ToDictionary(
        pair => pair.Choice.Key,
        pair => pair.Box.SelectedIndex is var index and >= 0 && index < pair.Choice.Values.Count ? pair.Choice.Values[index].Value : string.Empty,
        StringComparer.Ordinal);

    public bool SearchesByFormat(FindRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _choices.Any(pair => !pair.Choice.ForReplacement && request.Choice(pair.Choice.Key) is not null);
    }

    private Grid Layout()
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(ReplacementVisible ? "*,*" : "*"),
            ColumnSpacing = _metrics.SpacingSmall,
            RowSpacing = _metrics.SpacingSmall / 2,
        };
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        grid.Children.Add(ColumnHeader(_texts["find.format.find"], 0));
        if (ReplacementVisible) grid.Children.Add(ColumnHeader(_texts["find.format.replace"], 1));
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (choice, box) in _choices)
        {
            if (!rows.TryGetValue(choice.LabelKey, out var row))
            {
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var label = new TextBlock { Text = _texts[choice.LabelKey], FontSize = _metrics.FontSizeSmall, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis };
                Grid.SetRow(label, grid.RowDefinitions.Count - 1);
                Grid.SetColumnSpan(label, grid.ColumnDefinitions.Count);
                grid.Children.Add(label);
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                row = rows[choice.LabelKey] = grid.RowDefinitions.Count - 1;
            }
            Grid.SetRow(box, row);
            Grid.SetColumn(box, choice.ForReplacement ? 1 : 0);
            grid.Children.Add(box);
        }
        return grid;
    }

    private TextBlock ColumnHeader(string text, int column)
    {
        var header = new TextBlock { Text = text, FontSize = _metrics.FontSizeSmall }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(header, column);
        return header;
    }
}
