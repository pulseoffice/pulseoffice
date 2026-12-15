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
    private const double ListHeight = 360;

    private readonly IUserDictionary _words;
    private readonly ITextCatalog _texts;
    private readonly DialogChrome _chrome;
    private readonly ListBox _list = new() { MaxHeight = ListHeight, Background = Brushes.Transparent };
    private readonly TextBlock _empty;

    public UserWordsView(IUserDictionary words, DialogChrome chrome, ITextCatalog texts)
    {
        _words = words ?? throw new ArgumentNullException(nameof(words));
        _chrome = chrome ?? throw new ArgumentNullException(nameof(chrome));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _empty = chrome.Description(texts["dictionaries.words.empty"]);
        _list.Classes.Add("compact");
        _list.ItemTemplate = new FuncDataTemplate<string>((word, _) => word is null ? new TextBlock() : Row(word));
        AutomationProperties.SetName(_list, texts["dictionaries.words"]);

        Content = new StackPanel
        {
            Spacing = chrome.Metrics.SpacingMedium,
            Children =
            {
                new TextBlock { Text = texts["dictionaries.words"], FontSize = chrome.Metrics.FontSizeHeading, FontWeight = FontWeight.SemiBold },
                chrome.Description(texts["dictionaries.words.description"]),
                _empty,
                _list,
            },
        };

        Fill();
    }

    public IReadOnlyList<string> Shown => _list.ItemsSource as IReadOnlyList<string> ?? [];

    public void Remove(string word)
    {
        if (_words.Remove(word)) Fill();
    }

    private void Fill()
    {
        _list.ItemsSource = _words.Words.ToList();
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
