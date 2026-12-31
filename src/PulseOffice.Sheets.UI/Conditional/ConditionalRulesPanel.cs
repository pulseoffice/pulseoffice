using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Conditional;

public interface IConditionalRuleEditing
{
    Task<bool> EditAsync(ConditionalRule rule, int position, CancellationToken ct);
}

public sealed class ConditionalRulesPanel : UserControl
{
    public const string ActionNew = "new";
    public const string ActionEdit = "edit";
    public const string ActionDuplicate = "duplicate";
    public const string ActionDelete = "delete";
    public const string ActionUp = "up";
    public const string ActionDown = "down";

    private readonly IConditionalRuleStore _store;
    private readonly Func<IReadOnlyList<CellRange>> _selection;
    private readonly IConditionalRuleEditing _editing;
    private readonly ConditionalEditorServices _services;
    private readonly ITextCatalog _texts;
    private readonly ListBox _list = new();
    private readonly PanelActionBar _actions;
    private readonly IconChoiceGroup _scope;
    private readonly TextBlock _empty = new();
    private List<ConditionalRule> _rules = [];
    private List<int> _visible = [];
    private int _dragFrom = -1;
    private readonly Func<string, string> _shownFormula;

    public ConditionalRulesPanel(
        IConditionalRuleStore store, Func<IReadOnlyList<CellRange>> selection, IConditionalRuleEditing editing, ConditionalEditorServices services, ITextCatalog texts,
        Func<string, string> shownFormula)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _selection = selection ?? throw new ArgumentNullException(nameof(selection));
        _editing = editing ?? throw new ArgumentNullException(nameof(editing));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _shownFormula = shownFormula ?? throw new ArgumentNullException(nameof(shownFormula));

        _rules = [.. store.Rules()];
        _scope = new IconChoiceGroup(
        [
            new IconChoice("selection", string.Empty, texts.Format("conditional.scope.selection", Shown(selection()))),
            new IconChoice("sheet", string.Empty, texts["conditional.scope.sheet"]),
        ], null, texts["conditional.scope"], _rules.Any(Covers) ? 0 : 1, showLabels: true);
        _scope.SelectionChanged += (_, _) => Refresh(-1);

        _actions = new PanelActionBar(services.Icons,
        [
            new PanelAction(ActionNew, "panel.style.new", texts["conditional.action.new"]),
            new PanelAction(ActionEdit, "panel.style.edit", texts["conditional.action.edit"]),
            new PanelAction(ActionDuplicate, "ui.duplicate", texts["conditional.action.duplicate"]),
            new PanelAction(ActionDelete, "ui.delete", texts["conditional.action.delete"]),
            new PanelAction(ActionUp, "ui.chevronUp", texts["conditional.action.up"]) { StartsGroup = true },
            new PanelAction(ActionDown, "ui.chevronDown", texts["conditional.action.down"]),
        ]);
        _actions.Invoked += (_, key) => Launch(key);

        _list.Classes.Add("panelList");
        AutomationProperties.SetName(_list, texts["conditional.rules"]);
        _list.SelectionChanged += (_, _) => UpdateActions();
        _list.DoubleTapped += (_, _) => Launch(ActionEdit);
        _list.KeyDown += (_, e) =>
        {
            var action = e.Key switch
            {
                Key.Delete => ActionDelete,
                Key.Enter => ActionEdit,
                Key.Up when e.KeyModifiers.HasFlag(KeyModifiers.Alt) => ActionUp,
                Key.Down when e.KeyModifiers.HasFlag(KeyModifiers.Alt) => ActionDown,
                Key.Space => "stop",
                _ => null,
            };
            if (action is null) return;
            e.Handled = true;
            if (action == "stop") ToggleStop();
            else Launch(action);
        };

        _list.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed) _dragFrom = RowAt(e.Source);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _list.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            var from = _dragFrom;
            _dragFrom = -1;
            if (from < 0) return;
            var point = e.GetPosition(_list);
            var target = _list.GetVisualDescendants().OfType<ListBoxItem>()
                .FirstOrDefault(item => item.Bounds.Height > 0 && item.TranslatePoint(new Point(0, 0), _list) is { } origin
                    && point.Y >= origin.Y && point.Y < origin.Y + item.Bounds.Height);
            if (target is not null && _list.IndexFromContainer(target) is var to and >= 0 && to != from) MoveVisible(from, to);
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);

        _empty.Text = texts["conditional.empty"];
        _empty.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium));
        _empty.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var frame = new Border
        {
            BorderThickness = new Thickness(1),
            Child = new Grid { Children = { _list, _empty } },
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BorderBrushProperty, Palette.Keys.Border)
         .Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        var hint = new TextBlock { Text = texts["conditional.order.hint"], TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        Content = new PulseOffice.UI.Controls.Panels.FlexibleStack(frame, _ => 200, _scope, _actions, frame, hint)
            .Sized(PulseOffice.UI.Controls.Panels.FlexibleStack.SpacingProperty, m => m.SpacingMedium)
            .Sized(PulseOffice.UI.Controls.Panels.FlexibleStack.MarginProperty, m => new Thickness(m.SpacingSmall));
        AutomationProperties.SetName(this, texts["conditional.rules"]);
        Refresh(_visible.Count > 0 ? 0 : -1);
    }

    public IReadOnlyList<ConditionalRule> Rules => _rules;

    public ListBox List => _list;

    public PanelActionBar Actions => _actions;

    public IconChoiceGroup Scope => _scope;

    public Task? Pending { get; private set; }

    public void Reload()
    {
        var selected = _list.SelectedIndex >= 0 && _list.SelectedIndex < _visible.Count ? _visible[_list.SelectedIndex] : -1;
        _rules = [.. _store.Rules()];
        Refresh(Math.Min(selected, _rules.Count - 1));
    }

    public void FollowSelection()
    {
        if (_scope.SelectedIndex == 1) return;
        var selected = _list.SelectedIndex >= 0 && _list.SelectedIndex < _visible.Count ? _visible[_list.SelectedIndex] : -1;
        Refresh(selected);
    }

    public async Task Act(string key)
    {
        var selected = _list.SelectedIndex;
        var position = selected >= 0 && selected < _visible.Count ? _visible[selected] : -1;
        switch (key)
        {
            case ActionNew:
                if (!await _editing.EditAsync(_services.Catalog.Default(ConditionalRuleKind.CellValue, _selection()[0]) with { AdditionalRanges = [.. _selection().Skip(1)] }, -1, CancellationToken.None).ConfigureAwait(true)) return;
                _rules = [.. _store.Rules()];
                Refresh(0);
                break;
            case ActionEdit when position >= 0:
                if (await _editing.EditAsync(_rules[position], position, CancellationToken.None).ConfigureAwait(true)) Reload();
                break;
            case ActionDuplicate when position >= 0:
                Commit(_rules.Take(position + 1).Append(_rules[position]).Concat(_rules.Skip(position + 1)), ActionDuplicate, position + 1);
                break;
            case ActionDelete when position >= 0:
                Commit(_rules.Where((_, index) => index != position), ActionDelete, Math.Min(position, _rules.Count - 2));
                break;
            case ActionUp when selected > 0:
                MoveRule(position, _visible[selected - 1]);
                break;
            case ActionDown when selected >= 0 && selected < _visible.Count - 1:
                MoveRule(position, _visible[selected + 1] + 1);
                break;
        }
    }

    public void MoveVisible(int from, int to)
    {
        if (from < 0 || to < 0 || from >= _visible.Count || to >= _visible.Count || from == to) return;
        var moved = _rules.ToList();
        var rule = moved[_visible[from]];
        var destination = _visible[to];
        moved.RemoveAt(_visible[from]);
        moved.Insert(destination, rule);
        Commit(moved, ActionUp, destination);
    }

    public void ToggleStop(int position)
    {
        if (position < 0 || position >= _rules.Count) return;
        var changed = _rules.ToList();
        changed[position] = changed[position] with { StopIfTrue = !changed[position].StopIfTrue };
        Commit(changed, "stop", position);
    }

    private void ToggleStop()
    {
        var selected = _list.SelectedIndex;
        if (selected >= 0 && selected < _visible.Count) ToggleStop(_visible[selected]);
    }

    private void Launch(string key)
    {
        if (Pending is { IsCompleted: false }) return;
        var running = Act(key);
        Pending = running;
        running.ContinueWith(
            failed => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failed.Exception!.GetBaseException())),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private void Commit(IEnumerable<ConditionalRule> after, string action, int focus)
    {
        _store.Replace([.. after], _texts[action == "stop" ? "condition.stopIfTrue" : $"conditional.action.{action}"]);
        _rules = [.. _store.Rules()];
        Refresh(focus);
    }

    private int RowAt(object? source)
    {
        var item = (source as Avalonia.Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        return item is null ? -1 : _list.IndexFromContainer(item);
    }

    private void MoveRule(int from, int before)
    {
        var moved = _rules.ToList();
        var rule = moved[from];
        moved.RemoveAt(from);
        var destination = before > from ? before - 1 : before;
        moved.Insert(destination, rule);
        Commit(moved, before > from ? ActionDown : ActionUp, destination);
    }

    private bool Covers(ConditionalRule rule)
    {
        var selection = _selection();
        return rule.Ranges.Any(range => selection.Any(range.IntersectsWith));
    }

    private string Shown(IReadOnlyList<CellRange> areas) => string.Join(", ", areas.Take(ShownAreas)) + (areas.Count > ShownAreas ? ", …" : string.Empty);

    private const int ShownAreas = 4;

    private void Refresh(int focusRule)
    {
        _scope.Relabel(0, _texts.Format("conditional.scope.selection", Shown(_selection())));
        var sheetScope = _scope.SelectedIndex == 1;
        _visible = [.. Enumerable.Range(0, _rules.Count).Where(index => sheetScope || Covers(_rules[index]))];
        _list.ItemsSource = _visible.Select(index => Row(_rules[index], index)).ToList();
        _empty.IsVisible = _visible.Count == 0;
        var target = _visible.IndexOf(focusRule);
        _list.SelectedIndex = target >= 0 ? target : (_visible.Count > 0 ? 0 : -1);
        UpdateActions();
    }

    private void UpdateActions()
    {
        var selected = _list.SelectedIndex;
        var has = selected >= 0;
        _actions.SetEnabled(ActionEdit, has);
        _actions.SetEnabled(ActionDuplicate, has);
        _actions.SetEnabled(ActionDelete, has);
        _actions.SetEnabled(ActionUp, has && selected > 0);
        _actions.SetEnabled(ActionDown, has && selected < _visible.Count - 1);
    }

    private Control Row(ConditionalRule rule, int index)
    {
        var preview = new ConditionalRulePreview(_services.Painting, _texts["conditional.sample"]) { Rule = rule }.Sized(ConditionalRulePreview.HeightProperty, m => m.Scaled(28)).Sized(ConditionalRulePreview.WidthProperty, m => m.Scaled(56));
        var description = _services.Catalog.Describe(rule, _texts, _shownFormula);
        var title = new TextBlock { Text = description, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        var range = new TextBlock { Text = _texts.Format("conditional.appliesToValue", rule.RangeText), TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var stop = new CheckBox { Content = _texts["conditional.stopShort"], IsChecked = rule.StopIfTrue }.Sized(CheckBox.FontSizeProperty, m => m.FontSizeSmall);
        AutomationProperties.SetName(stop, _texts["condition.stopIfTrue"]);
        ToolTip.SetTip(stop, _texts["condition.stopIfTrue"]);
        stop.Click += (_, _) => ToggleStop(index);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 2) }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        grid.Children.Add(preview);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, range, stop } };
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        AutomationProperties.SetName(grid, $"{index + 1}. {description}, {rule.RangeText}");
        return grid;
    }
}
