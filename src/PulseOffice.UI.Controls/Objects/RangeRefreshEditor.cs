using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Objects;

public sealed record RangeRefreshChoice(RangeLinkRefresh Refresh, bool All);

public sealed class RangeRefreshEditor : UserControl
{
    private const int UsualMinutes = 10;

    private readonly ComboBox _mode;
    private readonly NumberBox _minutes;
    private readonly Control _interval;
    private readonly Button _apply;
    private RangeLinkRefresh _current = RangeLinkRefresh.Manual;

    public event EventHandler<RangeRefreshChoice>? Chosen;

    public RangeRefreshEditor(ITextCatalog texts, bool several)
    {
        ArgumentNullException.ThrowIfNull(texts);
        _mode = new ComboBox { VerticalAlignment = VerticalAlignment.Center, ItemsSource = new[] { texts["links.refresh.manual"], texts["links.refresh.open"], texts["links.refresh.periodic"] } };
        AutomationProperties.SetName(_mode, texts["links.refresh"]);
        _minutes = new NumberBox(new NumberEntry(new NumericBounds(RangeLinkRefresh.ShortestMinutes, RangeLinkRefresh.LongestMinutes), true, System.Globalization.CultureInfo.CurrentCulture), UsualMinutes)
        {
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(_minutes, texts["links.refresh.minutes"]);
        _interval = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { _minutes, new TextBlock { Text = texts["links.refresh.minutes"], VerticalAlignment = VerticalAlignment.Center } },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _apply = Action(texts["links.refresh.apply"], false);
        var all = Action(texts["links.refresh.applyAll"], true);
        all.IsVisible = several;
        _mode.SelectionChanged += (_, _) => Reflect();
        _minutes.ValueCommitted += (_, _) => Reflect();
        _minutes.ValueTyped += (_, _) => Reflect();

        var row = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { new TextBlock { Text = texts["links.refresh"], VerticalAlignment = VerticalAlignment.Center }, _mode, _interval, _apply, all },
        }.Sized(WrapPanel.ItemSpacingProperty, m => m.SpacingSmall).Sized(WrapPanel.LineSpacingProperty, m => m.SpacingSmall);
        Content = row;
        Show(null);
    }

    public void Show(RangeLinkRefresh? refresh)
    {
        IsVisible = refresh is not null;
        if (refresh is null) return;
        _current = refresh;
        _mode.SelectedIndex = (int)refresh.Update;
        if (refresh.Update == RangeLinkUpdate.Periodic) _minutes.Value = refresh.Minutes;
        Reflect();
    }

    private RangeLinkRefresh Value => (RangeLinkUpdate)Math.Max(0, _mode.SelectedIndex) switch
    {
        RangeLinkUpdate.OnOpen => RangeLinkRefresh.OnOpen,
        RangeLinkUpdate.Periodic => RangeLinkRefresh.Every((int)_minutes.Read()),
        _ => RangeLinkRefresh.Manual,
    };

    private void Reflect()
    {
        _interval.IsVisible = _mode.SelectedIndex == (int)RangeLinkUpdate.Periodic;
        _apply.IsEnabled = Value != _current;
    }

    private Button Action(string label, bool all)
    {
        var button = new Button { Content = label, VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => Chosen?.Invoke(this, new RangeRefreshChoice(Value, all));
        return button;
    }
}
