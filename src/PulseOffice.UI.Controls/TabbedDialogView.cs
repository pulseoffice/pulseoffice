using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record DialogTab(string Title, Func<Control> Build);

public sealed class TabbedDialogView : UserControl, IDialogContent, IDialogFooterOwner
{
    static TabbedDialogView() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<TabbedDialogView>(null);

    private readonly List<(string Title, DialogScroller Page)> _tabs = [];
    private readonly PageTabStrip _strip;
    private readonly SelectedPageHost _host = new();
    private readonly Func<object?> _collect;
    private readonly Func<Task<int?>>? _problemTabAsync;

    private int _current = -1;
    private bool _confirming;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; private set; }

    public TabbedDialogView(
        IReadOnlyList<DialogTab> tabs, Func<object?> collect, ITextCatalog texts, int initialTab = 0, Func<Task<int?>>? problemTabAsync = null)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        _collect = collect ?? throw new ArgumentNullException(nameof(collect));
        _problemTabAsync = problemTabAsync;
        ArgumentNullException.ThrowIfNull(texts);

        foreach (var tab in tabs)
        {
            var page = new DialogScroller(tab.Build());
            _tabs.Add((tab.Title, page));
            _host.Children.Add(page);
        }

        _strip = new PageTabStrip([.. tabs.Select(tab => tab.Title)], initialTab) { ListName = texts["a11y.sections"] };
        _strip.SelectionChanged += (_, index) => Show(index);
        _strip.IsVisible = tabs.Count > 1;

        _host.Sized(Grid.MarginProperty, m => new Thickness(0, tabs.Count > 1 ? m.SpacingMedium : 0, 0, 0));

        Footer = new DialogFooter()
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["prompt.confirm"], () => _ = ConfirmAsync(), primary: true);

        Grid.SetRow(_host, 1);
        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children =
            {
                _strip,
                _host,
            },
        };

        Show(Math.Clamp(initialTab, 0, Math.Max(0, _tabs.Count - 1)));
    }

    public int CurrentTab => _current;

    public double StripWidth
    {
        get
        {
            _strip.Measure(Size.Infinity);
            return _strip.DesiredSize.Width;
        }
    }

    private async Task ConfirmAsync()
    {
        if (_confirming) return;
        _confirming = true;
        try
        {
            if (_problemTabAsync is not null && await _problemTabAsync().ConfigureAwait(true) is { } index) Show(index);
            else Completed?.Invoke(this, _collect());
        }
        finally
        {
            _confirming = false;
        }
    }

    private void Show(int index)
    {
        if (index == _current || index < 0 || index >= _tabs.Count) return;

        _current = index;
        _strip.Select(index);

        for (var i = 0; i < _tabs.Count; i++)
        {
            var selected = i == index;
            var page = _tabs[i].Page;
            page.Opacity = selected ? 1 : 0;
            page.IsHitTestVisible = selected;
            page.IsEnabled = selected;
            page.ZIndex = selected ? 1 : 0;
        }
        _host.Expose(_tabs[index].Page);
    }
}

internal sealed class SelectedPageHost : Grid
{
    private Control? _exposed;

    public void Expose(Control page)
    {
        _exposed = page;
        (Avalonia.Automation.Peers.ControlAutomationPeer.FromElement(this) as Accessibility.ExposedChildrenAutomationPeer)?.Refresh();
    }

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() =>
        new Accessibility.ExposedChildrenAutomationPeer(this, child => ReferenceEquals(child, _exposed));
}
