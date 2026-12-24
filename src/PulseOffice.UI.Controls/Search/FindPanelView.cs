using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Search;

public interface IFindPanelSource
{
    IFindReplaceTarget? Target();

    void Highlight(FindRequest request);

    void ClearHighlights();

    event EventHandler? Changed
    {
        add { }
        remove { }
    }
}

public sealed class FindPanelView : UserControl
{
    private readonly IFindPanelSource _source;
    private readonly ITextCatalog _texts;
    private readonly TextBox _query;
    private readonly TextBox _replacement;
    private readonly ToggleButton _unfold;
    private readonly Button _replace;
    private readonly Button _replaceAll;
    private readonly Button _findAll;
    private readonly ListBox _found;
    private readonly StackPanel _replaceRow;
    private readonly StackPanel _options;
    private readonly FindChoicesGrid _choices;
    private readonly TextBlock _summary;
    private readonly List<(FindOption Option, CheckBox Box)> _boxes = [];
    private readonly Avalonia.Threading.DispatcherTimer _typing;
    private bool _settingQuery;
    private readonly Button _querySpecial;
    private readonly Button _replacementSpecial;

    public FindPanelView(
        IFindPanelSource source, ITextCatalog texts,
        string initialQuery = "", Action<string>? queryChanged = null, bool replaceUnfolded = false)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _query = new TextBox { PlaceholderText = texts["find.query"], Text = initialQuery };
        Avalonia.Automation.AutomationProperties.SetName(_query, texts["find.query"]);
        _replacement = new TextBox { PlaceholderText = texts["find.replacement"] };
        Avalonia.Automation.AutomationProperties.SetName(_replacement, texts["find.replacement"]);
        _options = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall / 2);
        _choices = new FindChoicesGrid(texts) { ReplacementVisible = replaceUnfolded };
        _choices.Changed += (_, _) => Refresh();
        _summary = new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Avalonia.Automation.AutomationProperties.SetLiveSetting(_summary, Avalonia.Automation.AutomationLiveSetting.Polite);

        var previous = new Button { Content = texts["find.previous"] };
        var next = new Button { Content = texts["find.next"] };
        next.Classes.Add("dialogPrimary");
        _findAll = new Button { Content = texts["find.all"] };
        _findAll.Click += (_, _) => FindAll();
        _found = new ListBox { IsVisible = false, SelectionMode = SelectionMode.Single }.Sized(ListBox.MaxHeightProperty, m => m.Scaled(240));
        Avalonia.Automation.AutomationProperties.SetName(_found, texts["find.all"]);
        _found.SelectionChanged += (_, _) =>
        {
            if (_found.SelectedItem is ListBoxItem { Tag: FoundItem item }) _source.Target()?.Reveal(item);
        };
        _unfold = new ToggleButton { Content = texts["find.panel.replace"], IsChecked = replaceUnfolded };
        Avalonia.Automation.AutomationProperties.SetName(_unfold, texts["find.panel.replace"]);
        _replace = new Button { Content = texts["find.replace"] };
        _replaceAll = new Button { Content = texts["find.replaceAll"] };
        previous.Click += (_, _) => Go(backwards: true);
        next.Click += (_, _) => Go(backwards: false);
        _unfold.IsCheckedChanged += (_, _) => Unfold(_unfold.IsChecked == true);
        _replace.Click += (_, _) => Replace();
        _replaceAll.Click += (_, _) => ReplaceAll();

        _typing = new Avalonia.Threading.DispatcherTimer { Interval = TypingPause };
        _typing.Tick += (_, _) => Refresh();
        _query.TextChanged += (_, _) =>
        {
            queryChanged?.Invoke(_query.Text ?? string.Empty);
            if (_settingQuery || TypingPause <= TimeSpan.Zero)
            {
                Refresh();
                return;
            }
            _summary.Text = string.Empty;
            _typing.Stop();
            _typing.Start();
        };
        _query.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            Go(backwards: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        };
        _replacement.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift)) ReplaceAll();
            else Replace();
            e.Handled = true;
        };

        _querySpecial = SpecialButton(_query, special => special.InQuery, special => special.QueryCode(CheckedOptions()));
        _replacementSpecial = SpecialButton(_replacement, special => special.InReplacement, special => special.Code);

        _replaceRow = new StackPanel
        {
            IsVisible = replaceUnfolded,
            Children =
            {
                _replacement,
                new WrapPanel { Orientation = Orientation.Horizontal, Children = { _replace, _replaceAll, _replacementSpecial } }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        _query.TabIndex = 0;
        _replacement.TabIndex = 1;
        Content = new PulseOffice.UI.Controls.Dialogs.DialogScroller(new StackPanel
        {
            [KeyboardNavigation.TabNavigationProperty] = KeyboardNavigationMode.Local,
            Children =
            {
                _query,
                new WrapPanel { Orientation = Orientation.Horizontal, Children = { previous, next, _findAll, _unfold, _querySpecial } }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall),
                _replaceRow,
                _options,
                _choices,
                _summary,
                _found,
            },
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingMedium)));
    }

    private Button SpecialButton(TextBox field, Func<FindSpecial, bool> applies, Func<FindSpecial, string> code)
    {
        var label = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = _texts["find.special"], VerticalAlignment = VerticalAlignment.Center },
                new IconView(InterfaceGlyphs.ChevronDown, m => m.IconSize - 6) { VerticalAlignment = VerticalAlignment.Center }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary),
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        var button = new Button { Content = label, IsVisible = false };
        Avalonia.Automation.AutomationProperties.SetName(button, _texts["find.special"]);
        button.Click += (_, _) =>
        {
            var specials = _source.Target()?.Specials.Where(applies).ToList() ?? [];
            if (specials.Count == 0) return;
            var menu = new MenuFlyout();
            foreach (var special in specials)
            {
                var inserted = code(special);
                var item = new MenuItem { Header = special.Label(_texts[special.LabelKey], inserted) };
                item.Click += (_, _) => InsertSpecial(field, inserted);
                menu.Items.Add(item);
            }
            menu.ShowAt(button);
        };
        return button;
    }

    private static void InsertSpecial(TextBox field, string code)
    {
        var text = field.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(field.SelectionStart, field.SelectionEnd), 0, text.Length);
        var end = Math.Clamp(Math.Max(field.SelectionStart, field.SelectionEnd), 0, text.Length);
        field.Text = text[..start] + code + text[end..];
        field.CaretIndex = start + code.Length;
        field.Focus();
    }

    public static TimeSpan TypingPause { get; } = TimeSpan.FromMilliseconds(150);

    public bool RefreshPending => _typing.IsEnabled;

    public string Query
    {
        get => _query.Text ?? string.Empty;
        set
        {
            _settingQuery = true;
            try
            {
                _query.Text = value;
            }
            finally
            {
                _settingQuery = false;
            }
        }
    }

    public string Replacement
    {
        get => _replacement.Text ?? string.Empty;
        set => _replacement.Text = value;
    }

    public bool ReplaceUnfolded => _replaceRow.IsVisible;

    public string Summary => _summary.Text ?? string.Empty;

    public void Unfold(bool replace)
    {
        if (_unfold.IsChecked != replace) _unfold.IsChecked = replace;
        if (_replaceRow.IsVisible == replace) return;
        _replaceRow.IsVisible = replace;
        _choices.ReplacementVisible = replace;
        Rebuild();
        if (replace && IsAttachedToVisualTree()) _replacement.Focus();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _source.Changed += OnSourceChanged;
        Rebuild();
        _query.Focus();
        var shown = _query.Text;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _query.Focus();
            if (_query.Text == shown) _query.SelectAll();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _source.Changed -= OnSourceChanged;
        _typing.Stop();
        _source.ClearHighlights();
        base.OnDetachedFromVisualTree(e);
    }

    private bool IsAttachedToVisualTree() => TopLevel.GetTopLevel(this) is not null;

    private void OnSourceChanged(object? sender, EventArgs e) => Rebuild();

    public void Rebuild()
    {
        var checkedKeys = _boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Option.Key).ToHashSet(StringComparer.Ordinal);
        _boxes.Clear();
        _options.Children.Clear();
        var target = _source.Target();
        foreach (var option in target?.Options ?? Array.Empty<FindOption>())
        {
            var box = new CheckBox { Content = _texts[option.LabelKey], IsChecked = checkedKeys.Contains(option.Key) || option.Initial };
            box.IsCheckedChanged += (_, _) => Refresh();
            _boxes.Add((option, box));
            _options.Children.Add(box);
        }
        _choices.Rebuild(target?.Choices ?? [], target?.IsReadOnly ?? true);
        var writable = target is { IsReadOnly: false };
        _replacement.IsEnabled = writable;
        _querySpecial.IsVisible = target?.Specials.Any(special => special.InQuery) ?? false;
        _replacementSpecial.IsVisible = target?.Specials.Any(special => special.InReplacement) ?? false;
        _replace.IsVisible = target?.SupportsReplace ?? false;
        _replace.IsEnabled = writable;
        _replaceAll.IsEnabled = writable;
        _findAll.IsVisible = target?.SupportsFindAll ?? false;
        Refresh();
    }

    public void Refresh()
    {
        _typing.Stop();
        var request = Request();
        if (_source.Target() is not { } target || !Searchable(request))
        {
            _source.ClearHighlights();
            _summary.Text = string.Empty;
            return;
        }
        _summary.Text = target.Summarize(request) ?? string.Empty;
        _source.Highlight(request);
    }

    public void Go(bool backwards)
    {
        if (_typing.IsEnabled) Refresh();
        var request = Request();
        if (!Searchable(request) || _source.Target() is not { } target) return;
        _summary.Text = backwards && target.SupportsFindPrevious ? target.FindPrevious(request) : target.FindNext(request);
        if (_summary.Text.Length == 0) _summary.Text = target.Summarize(request) ?? string.Empty;
    }

    public IReadOnlyList<FoundItem> Found => [.. _found.Items.OfType<ListBoxItem>().Select(row => row.Tag).OfType<FoundItem>()];

    public void FindAll()
    {
        var request = Request();
        _found.Items.Clear();
        if (!Searchable(request) || _source.Target() is not { SupportsFindAll: true } target)
        {
            _found.IsVisible = false;
            return;
        }

        foreach (var item in target.FindAll(request))
            _found.Items.Add(new ListBoxItem { Content = item.Place + "   " + item.Value, Tag = item });
        _found.IsVisible = _found.Items.Count > 0;
        _summary.Text = target.Summarize(request) ?? string.Empty;
    }

    public void Replace()
    {
        var request = Request();
        if (!Searchable(request) || _source.Target() is not { IsReadOnly: false, SupportsReplace: true } target) return;
        _summary.Text = target.Replace(request);
        ClearFound();
        if (_summary.Text.Length == 0) _summary.Text = target.Summarize(request) ?? string.Empty;
    }

    public void ReplaceAll()
    {
        var request = Request();
        if (!Searchable(request) || _source.Target() is not { IsReadOnly: false } target) return;
        _summary.Text = target.ReplaceAll(request);
        ClearFound();
    }

    private void ClearFound()
    {
        _found.Items.Clear();
        _found.IsVisible = false;
    }

    private bool Searchable(FindRequest request) => request.Query.Length > 0 || _choices.SearchesByFormat(request);

    private HashSet<string> CheckedOptions() =>
        _boxes.Where(pair => pair.Box.IsChecked == true).Select(pair => pair.Option.Key).ToHashSet(StringComparer.Ordinal);

    private FindRequest Request() => new(
        _query.Text ?? string.Empty,
        _replaceRow.IsVisible ? _replacement.Text ?? string.Empty : string.Empty,
        CheckedOptions())
    {
        Choices = _choices.Values(),
    };
}
