using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ListPanel : UserControl
{
    private const double LeastListHeight = 96;

    private readonly ListPanelModel _model;
    private readonly ITextCatalog _texts;
    private readonly IIconCatalog _icons;
    private readonly ListBox _list = new();
    private readonly TextBlock _empty = new();
    private bool _filling;

    public ListPanel(IListPanelSource source, IIconCatalog icons, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(source);
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _model = new ListPanelModel(source);

        Search = new PanelSearchBox(icons, texts["listPanel.search"]);
        Search.TextChanged += (_, _) => _model.Search = Search.Text;
        Search.Descend += (_, _) => _list.Focus();

        Actions = new PanelActionBar(icons,
            [
                new PanelAction(ListPanelActions.GoTo, "link.place.next", texts["listPanel.goTo"]),
                .. source.Actions.Select(action => new PanelAction(action.Key, action.Icon, action.Tip) { StartsGroup = action.StartsGroup }),
            ]);
        Actions.Invoked += (_, key) => Launch(key);

        AutomationProperties.SetName(_list, source.Name);
        _list.MinHeight = 220;
        _list.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            _model.Select(_list.SelectedIndex);
            UpdateActions();
        };
        _list.DoubleTapped += (_, _) => Launch(source.DefaultAction is { } preferred && _model.CanAct(preferred) ? preferred : ListPanelActions.GoTo);
        _list.KeyDown += (_, e) =>
        {
            var action = e.Key switch
            {
                Key.Enter when e.KeyModifiers == KeyModifiers.None => source.DefaultAction ?? ListPanelActions.GoTo,
                Key.Delete => ListPanelActions.Delete,
                Key.F2 => source.Actions.Any(candidate => candidate.Key == ListPanelActions.Rename) ? ListPanelActions.Rename : ListPanelActions.Edit,
                _ => null,
            };
            if (action is null || !_model.CanAct(action)) return;
            e.Handled = true;
            Launch(action);
        };

        _empty.Text = source.EmptyText;
        _empty.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium));
        _empty.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var frame = new PanelListFrame(_list, _empty);
        var stack = new FlexibleStack(frame, m => m.Scaled(LeastListHeight), Search, Actions, frame)
            .Sized(FlexibleStack.SpacingProperty, m => m.SpacingMedium).Sized(FlexibleStack.MarginProperty, m => new Thickness(m.SpacingSmall));
        if (source.Hint is { Length: > 0 } hint)
            stack.Children.Add(new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        Content = stack;
        AutomationProperties.SetName(this, source.Name);

        _model.Refreshed += (_, _) => Fill();
        _model.ActionsChanged += (_, _) => UpdateActions();
        AttachedToVisualTree += (_, _) => _model.Attach();
        DetachedFromVisualTree += (_, _) => _model.Detach();
        Fill();
    }

    public ListPanelModel Model => _model;

    public ListBox List => _list;

    public PanelSearchBox Search { get; }

    public PanelActionBar Actions { get; }

    public Task? Pending { get; private set; }

    public Task<bool> Act(string action) => _model.ActAsync(action, CancellationToken.None);

    private void Launch(string action)
    {
        if (Pending is { IsCompleted: false }) return;
        var running = Act(action);
        Pending = running;
        running.ContinueWith(
            failed => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failed.Exception!.GetBaseException())),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private void Fill()
    {
        _filling = true;
        _list.ItemsSource = _model.Rows.Select(Row).ToList();
        _list.SelectedIndex = _model.SelectedIndex;
        _filling = false;
        _empty.IsVisible = _model.Rows.Count == 0;
        UpdateActions();
    }

    private void UpdateActions()
    {
        foreach (var key in Actions.Keys) Actions.SetEnabled(key, _model.CanAct(key));
    }

    private Control Row(ListPanelRow row)
    {
        var title = new TextBlock { Text = row.Title, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title } };
        var secondary = string.Join(" · ", new[] { row.Group, row.Detail }.Where(text => !string.IsNullOrEmpty(text)));
        if (secondary.Length > 0)
            lines.Children.Add(new TextBlock { Text = secondary, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
        ToolTip.SetTip(lines, secondary.Length > 0 ? row.Title + "\n" + secondary : row.Title);

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 2), Background = Brushes.Transparent };
        grid.Children.Add(lines);
        if (row.CanGoTo && _icons.Find("link.place.next") is { } geometry)
        {
            var go = new Button
            {
                Content = new IconView(geometry, m => m.IconSize - 2),
                Padding = new Thickness(2),
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
            };
            go.Classes.Add("ribbon");
            ToolTip.SetTip(go, _texts["listPanel.goTo"]);
            AutomationProperties.SetName(go, _texts["listPanel.goTo"] + ": " + row.Title);
            go.Click += (_, args) =>
            {
                args.Handled = true;
                _model.Select(row.Key);
                Launch(ListPanelActions.GoTo);
            };
            Grid.SetColumn(go, 1);
            grid.Children.Add(go);
        }
        AutomationProperties.SetName(grid, secondary.Length > 0 ? row.Title + ", " + secondary : row.Title);
        return grid;
    }
}

public interface IListPanels
{
    ListPanel? Shown(string key);

    void Show(string key, Func<IListPanelSource> source);
}

public sealed class ListPanels(ISidePanelHost host, IIconCatalog icons, ITextCatalog texts) : IListPanels
{
    private readonly Dictionary<string, ListPanel> _shown = new(StringComparer.Ordinal);

    public ListPanel? Shown(string key) => _shown.GetValueOrDefault(key);

    public void Show(string key, Func<IListPanelSource> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        host.Register(new SidePanelPage(key, () =>
        {
            var panel = new ListPanel(source(), icons, texts);
            _shown[key] = panel;
            return panel;
        }));
        host.Show(key);
    }
}
