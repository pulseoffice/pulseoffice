using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Objects;

public sealed record ExternalLink(string Id, string Name, string Path, bool Available)
{
    public RangeLinkRefresh? Refresh { get; init; }
}

public enum ExternalLinkAction { Update, ChangeSource, Break, Refresh, RefreshAll }

public sealed record ExternalLinkRequest(string Id, ExternalLinkAction Action)
{
    public RangeLinkRefresh Refresh { get; init; } = RangeLinkRefresh.Manual;
}

public sealed class ExternalLinksView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly ListBox _list;
    private readonly IReadOnlyList<ExternalLink> _links;
    private readonly Button[] _actions;
    private readonly RangeRefreshEditor _refresh;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public ExternalLinksView(IReadOnlyList<ExternalLink> links, ITextCatalog texts, string? selected = null)
    {
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(texts);
        _links = links;

        _list = new ListBox
        {
            ItemsSource = links.Select(link => Row(link, texts)).ToList(),
            SelectedIndex = links.Count > 0 ? Math.Max(0, links.ToList().FindIndex(link => link.Id == selected)) : -1,
        }.Sized(ListBox.HeightProperty, m => 240 * m.DialogScale);

        Button Action(string key, ExternalLinkAction action)
        {
            var button = new Button { Content = texts[key] };
            button.Click += (_, _) =>
            {
                if (_list.SelectedIndex is var index && index >= 0 && index < _links.Count)
                    Completed?.Invoke(this, new ExternalLinkRequest(_links[index].Id, action));
            };
            return button;
        }

        _actions =
        [
            Action("links.update", ExternalLinkAction.Update),
            Action("links.changeSource", ExternalLinkAction.ChangeSource),
            Action("links.break", ExternalLinkAction.Break),
        ];
        _refresh = new RangeRefreshEditor(texts, links.Count(link => link.Refresh is not null) > 1);
        _refresh.Chosen += (_, chosen) =>
        {
            if (_list.SelectedIndex is var index && index >= 0 && index < _links.Count)
                Completed?.Invoke(this, new ExternalLinkRequest(_links[index].Id, chosen.All ? ExternalLinkAction.RefreshAll : ExternalLinkAction.Refresh) { Refresh = chosen.Refresh });
        };
        _list.SelectionChanged += (_, _) => Refresh();
        Refresh();

        Footer = new DialogFooter().WithCancel(texts["document.close"], () => Completed?.Invoke(this, null));

        Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = texts[links.Count == 0 ? "links.empty" : "links.explanation"], TextWrapping = TextWrapping.Wrap }
                    .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                _list,
                new StackPanel { Orientation = Orientation.Horizontal, Children = { _actions[0], _actions[1], _actions[2] } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
                _refresh,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
    }

    private void Refresh()
    {
        var chosen = _list.SelectedIndex >= 0;
        foreach (var button in _actions) button.IsEnabled = chosen;
        _refresh.Show(chosen && _list.SelectedIndex < _links.Count ? _links[_list.SelectedIndex].Refresh : null);
    }

    private static Control Row(ExternalLink link, ITextCatalog texts) => new StackPanel
    {
        Spacing = 2,
        Children =
        {
            new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    new TextBlock { Text = link.Name, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = texts[link.Available ? "links.available" : "links.missing"], Foreground = link.Available ? Brushes.SeaGreen : Brushes.IndianRed },
                },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
            new TextBlock { Text = texts.Isolated(link.Path), TextTrimming = TextTrimming.PathSegmentEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize - 1)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        },
    }.Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2));
}
