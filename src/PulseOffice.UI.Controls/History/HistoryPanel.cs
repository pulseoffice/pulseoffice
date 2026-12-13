using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.History;

public interface IHistoryTimeline
{
    IReadOnlyList<string> Done { get; }

    IReadOnlyList<string> Undone { get; }

    void GoTo(int doneCount);

    event EventHandler? Changed;
}

public interface IHistoryTimelines
{
    IHistoryTimeline For(Control owner);
}

public sealed record HistoryRow(int DoneCount, string Title, bool IsUndone, bool IsCurrent);

public sealed class HistoryPanel : UserControl
{
    public const string PageKey = "history";

    private IHistoryTimeline _timeline;
    private readonly ITextCatalog _texts;
    private readonly IHistoryStepNames _names;
    private readonly DesignTokens.Metrics _metrics;
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Single };
    private bool _filling;

    public HistoryPanel(IHistoryTimeline timeline, ITextCatalog texts, IHistoryStepNames names, InterfaceDensity density = InterfaceDensity.Compact,
        IHistoryTimelines? timelines = null)
    {
        _timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _metrics = DesignTokens.For(density);
        _list.ItemTemplate = new FuncDataTemplate<HistoryRow>((row, _) => row is null ? null : Row(row));
        _list.SelectionChanged += (_, _) =>
        {
            if (_filling || _list.SelectedItem is not HistoryRow row || row.IsCurrent) return;
            _timeline.GoTo(row.DoneCount);
        };
        _list.AddHandler(KeyDownEvent, (_, args) =>
        {
            if (args.Key != Key.Enter || _list.SelectedItem is not HistoryRow row) return;
            _timeline.GoTo(row.DoneCount);
            args.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Avalonia.Automation.AutomationProperties.SetName(_list, texts["panel.history.title"]);
        Content = new Panels.PanelListFrame(_metrics, _list);
        _texts.LanguageChanged += (_, _) => Refill();
        AttachedToVisualTree += (_, _) =>
        {
            if (timelines is not null) _timeline = timelines.For(this);
            _timeline.Changed += OnChanged;
            Refill();
        };
        DetachedFromVisualTree += (_, _) => _timeline.Changed -= OnChanged;
        Refill();
    }

    public IReadOnlyList<HistoryRow> Rows { get; private set; } = [];

    public void Choose(int index)
    {
        if (index >= 0 && index < Rows.Count) _list.SelectedItem = Rows[index];
    }

    private void OnChanged(object? sender, EventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(Refill);

    private void Refill()
    {
        var done = _timeline.Done;
        var undone = _timeline.Undone;
        var rows = new List<HistoryRow> { new(0, _texts["history.panel.start"], false, done.Count == 0) };
        foreach (var end in RunEnds(done))
            rows.Add(new HistoryRow(end + 1, _names.Title(done[end]), false, end == done.Count - 1));
        foreach (var end in RunEnds(undone))
            rows.Add(new HistoryRow(done.Count + end + 1, _names.Title(undone[end]), true, false));
        Rows = rows;
        _filling = true;
        _list.ItemsSource = rows;
        _list.SelectedItem = rows.FirstOrDefault(row => row.IsCurrent);
        _filling = false;
    }

    private IEnumerable<int> RunEnds(IReadOnlyList<string> steps) =>
        Enumerable.Range(0, steps.Count).Where(index => index == steps.Count - 1 || !_names.IsTyping(steps[index]) || !_names.IsTyping(steps[index + 1]));

    private Control Row(HistoryRow row)
    {
        var text = new TextBlock
        {
            Text = row.Title,
            FontSize = _metrics.FontSize,
            FontWeight = row.IsCurrent ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2),
        };
        text.Themed(TextBlock.ForegroundProperty, row.IsUndone ? Palette.Keys.TextSecondary : Palette.Keys.TextPrimary);
        return text;
    }
}
