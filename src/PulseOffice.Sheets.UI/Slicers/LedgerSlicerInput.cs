using Avalonia.Automation;
using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Slicers;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Slicers;

namespace PulseOffice.Sheets.UI.Slicers;

public interface ILedgerSlicerInput
{
    void Attach(LedgerView view, Workbook workbook, UndoStack history, Func<bool> editable);

    void Handle(SlicerRequest request, Control owner, bool editable);
}

public sealed class LedgerSlicerInput(ILedgerSlicerActions actions, ISlicerLayout layout, IStatusBarService status, ITextCatalog texts) : ILedgerSlicerInput
{
    private readonly TimelinePeriods _periods = new();

    public void Attach(LedgerView view, Workbook workbook, UndoStack history, Func<bool> editable)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(editable);
        actions.Follow(workbook);
        view.SlicerRequested += (_, request) => Handle(request, view, editable());
        PlacedObject? selected = null;
        view.SelectedObjectChanged += (sender, placed) =>
        {
            selected = placed;
            Announce(sender as Control, workbook, placed);
        };
        void OnChanged(object? sender, EventArgs e)
        {
            actions.Follow(workbook);
            Announce(view.IsKeyboardFocusWithin ? TopLevel.GetTopLevel(view)?.FocusManager?.GetFocusedElement() as Control : null, workbook, selected);
        }

        view.AttachedToVisualTree += (_, _) => history.Changed += OnChanged;
        view.DetachedFromVisualTree += (_, _) => history.Changed -= OnChanged;
    }

    public void Handle(SlicerRequest request, Control owner, bool editable)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Part is SlicerPart.ScrollBack or SlicerPart.ScrollForward)
        {
            actions.Scroll(request.Placed.Id, content => Scrolled(content, request.Placed, request.Part == SlicerPart.ScrollBack ? -1 : 1));
            return;
        }
        if (!editable) return;
        if (request.Part == SlicerPart.Level)
        {
            ShowLevels(request.Placed.Id, owner);
            return;
        }

        var problem = (request.Part, request.Placed.Content) switch
        {
            (SlicerPart.Clear, SlicerObject) => actions.Choose(request.Placed.Id, null),
            (SlicerPart.Clear, TimelineObject) => actions.ChoosePeriod(request.Placed.Id, null, null),
            (SlicerPart.MultiSelect, SlicerObject) => actions.Change(request.Placed.Id, content => content is SlicerObject slicer ? slicer with { MultiSelect = !slicer.MultiSelect } : content),
            (SlicerPart.Item, SlicerObject slicer) => actions.Choose(request.Placed.Id, Chosen(slicer, request)),
            (SlicerPart.Period, TimelineObject timeline) => Period(timeline, request),
            _ => null,
        };
        if (problem is not null) status.Report(problem, NotificationSeverity.Warning);
    }

    private void Announce(Control? grid, Workbook workbook, PlacedObject? selected)
    {
        if (grid is null) return;
        var content = selected is null ? null : workbook.Sheets.SelectMany(sheet => sheet.Objects).FirstOrDefault(placed => placed.Id == selected.Id)?.Content as DataFilterObject;
        AutomationProperties.SetLiveSetting(grid, AutomationLiveSetting.Polite);
        AutomationProperties.SetItemStatus(grid, content is null ? null : texts.Format("slicer.announcement", texts[content is TimelineObject ? "slicer.kind.timeline" : "slicer.kind.slicer"], string.Join(", ", SlicerFallbackText.Lines(content)), texts[content.IsFiltering ? "slicer.state.filtered" : "slicer.state.all"]));
    }

    private void ShowLevels(string id, Control owner)
    {
        var menu = new MenuFlyout();
        foreach (var level in Enum.GetValues<TimelineLevel>())
        {
            var item = new MenuItem { Header = texts["slicer.level." + level] };
            item.Click += (_, _) =>
            {
                if (actions.Change(id, content => content is TimelineObject timeline ? timeline with { Level = level } : content) is { } problem)
                    status.Report(problem, NotificationSeverity.Warning);
            };
            menu.Items.Add(item);
        }
        menu.ShowAt(owner, showAtPointer: true);
    }

    private string? Period(TimelineObject timeline, SlicerRequest request)
    {
        var first = _periods.At(timeline.Level, timeline.First, request.First).First;
        var last = _periods.At(timeline.Level, timeline.First, request.Last).Last;
        if (request.Choice == SlicerChoice.Extend && timeline is { SelectedFirst: { } known, SelectedLast: { } end })
        {
            first = first < known ? first : known;
            last = last > end ? last : end;
        }
        return actions.ChoosePeriod(request.Placed.Id, first, last);
    }

    private IReadOnlyCollection<string>? Chosen(SlicerObject slicer, SlicerRequest request)
    {
        var plan = layout.Plan(slicer, new Avalonia.Size(1, 1));
        var pressed = plan.Items.Skip(request.First).Take(request.Last - request.First + 1).Select(item => item.Key).ToList();
        if (pressed.Count == 0) return null;
        var selected = slicer.Items.Where(item => item.Selected).Select(item => item.Key).ToHashSet(StringComparer.Ordinal);

        if (request.Choice == SlicerChoice.Extend)
        {
            var anchor = Enumerable.Range(0, plan.Items.Count).FirstOrDefault(index => plan.Items[index].Selected, request.First);
            var low = Math.Min(anchor, request.First);
            var high = Math.Max(anchor, request.Last);
            return [.. plan.Items.Skip(low).Take(high - low + 1).Select(item => item.Key)];
        }

        if (request.Choice != SlicerChoice.Toggle && !slicer.MultiSelect) return pressed;
        if (!slicer.IsFiltering && request.Choice == SlicerChoice.Toggle) return pressed;
        foreach (var key in pressed)
            if (!selected.Remove(key)) selected.Add(key);
        return selected;
    }

    private DataFilterObject Scrolled(DataFilterObject content, PlacedObject placed, int step)
    {
        var size = new Avalonia.Size(placed.Size.Width.ToPoints(), placed.Size.Height.ToPoints());
        switch (content)
        {
            case SlicerObject slicer:
                var plan = layout.Plan(slicer, size);
                return slicer with { FirstLine = Math.Clamp(plan.FirstLine + step, 0, plan.LastFirstLine) };
            case TimelineObject timeline:
                var strip = layout.Plan(timeline, size);
                var first = Math.Clamp(strip.FirstIndex + (step * Math.Max(1, strip.VisibleCount / 2)), 0, strip.LastFirstIndex);
                return timeline with { Scroll = _periods.At(timeline.Level, timeline.First, first).First };
            default:
                return content;
        }
    }
}
