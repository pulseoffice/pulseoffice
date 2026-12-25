using PulseOffice.Foundation.Text;
using PulseOffice.UI.Theming;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Text.Spelling;

namespace PulseOffice.UI.Controls.Dictionaries;

public sealed class UserWordsView : UserControl
{
    private readonly SearchFolding _folding = new();

    private const double ListHeight = 360;

    private readonly IUserDictionary _words;
    private readonly ITextCatalog _texts;
    private readonly DialogChrome _chrome;
    private readonly ListBox _list = new() { MaxHeight = ListHeight, Background = Brushes.Transparent };
    private readonly TextBlock _empty;
    private readonly TextBox _search = new();
    private readonly TextBox _entry = new();
    private readonly Button _add = new();

    public UserWordsView(IUserDictionary words, DialogChrome chrome, ITextCatalog texts)
    {
        _words = words ?? throw new ArgumentNullException(nameof(words));
        _chrome = chrome ?? throw new ArgumentNullException(nameof(chrome));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _empty = chrome.Description(texts["dictionaries.words.empty"]);
        _list.Classes.Add("compact");
        _list.ItemTemplate = new FuncDataTemplate<string>((word, _) => word is null ? new TextBlock() : Row(word));
        AutomationProperties.SetName(_list, texts["dictionaries.words"]);
        _search.PlaceholderText = texts["dictionaries.words.search"];
        AutomationProperties.SetName(_search, texts["dictionaries.words.search"]);
        _search.TextChanged += (_, _) => Fill();
        _entry.PlaceholderText = texts["dictionaries.words.new"];
        AutomationProperties.SetName(_entry, texts["dictionaries.words.new"]);
        _entry.KeyDown += (_, args) =>
        {
            if (args.Key != Avalonia.Input.Key.Enter) return;
            args.Handled = true;
            Add(_entry.Text ?? string.Empty);
        };
        _entry.TextChanged += (_, _) => _add.IsEnabled = Addable(_entry.Text ?? string.Empty);
        _add.Content = texts["dictionaries.words.add"];
        _add.IsEnabled = false;
        _add.Click += (_, _) => Add(_entry.Text ?? string.Empty);
        var adding = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        adding.Children.Add(_entry);
        Grid.SetColumn(_add, 1);
        adding.Children.Add(_add);

        Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = texts["dictionaries.words"], FontWeight = FontWeight.SemiBold }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading),
                chrome.Description(texts["dictionaries.words.description"]),
                adding,
                _search,
                _empty,
                _list,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        Fill();
    }

    public IReadOnlyList<string> Shown => _list.ItemsSource as IReadOnlyList<string> ?? [];

    public string Filter
    {
        get => _search.Text ?? string.Empty;
        set => _search.Text = value;
    }

    public bool Add(string word)
    {
        var trimmed = word.Trim();
        if (!Addable(trimmed)) return false;
        _words.Add(trimmed);
        _entry.Text = string.Empty;
        Fill();
        return true;
    }

    private bool Addable(string word) =>
        word.Trim() is { Length: > 0 } trimmed && !trimmed.Any(char.IsWhiteSpace) && !_words.Knows(trimmed);

    public void Remove(string word)
    {
        if (_words.Remove(word)) Fill();
    }

    private void Fill()
    {
        var filter = _folding.Query(Filter);
        _list.ItemsSource = _words.Words
            .Where(word => filter.Finds(word))
            .Order(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        _empty.Text = _words.Words.Count == 0 ? _texts["dictionaries.words.empty"] : _texts["dictionaries.words.none"];
        _empty.IsVisible = Shown.Count == 0;
        _list.IsVisible = Shown.Count > 0;
    }

    private Control Row(string word)
    {
        var label = _texts.Format("dictionaries.words.remove", word);
        var remove = new Button
        {
            Content = _chrome.Icon("ui.delete", 14),
            Padding = new Thickness(6),
            Background = Brushes.Transparent,
            BorderThickness = default,
            VerticalAlignment = VerticalAlignment.Center,
        };
        remove.Classes.Add("ribbon");
        ToolTip.SetTip(remove, label);
        AutomationProperties.SetName(remove, label);
        remove.Click += (_, _) => Remove(word);

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(new TextBlock { Text = word, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(remove, 1);
        row.Children.Add(remove);
        return row;
    }
}
