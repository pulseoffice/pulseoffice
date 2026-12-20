using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

public enum LedgerEntryMode { Ready, Enter, Edit, Point }

internal sealed class LedgerStatusSegments(
    IStatusBarService status, ITextCatalog texts, SheetSelection selection, ISelectionSummary summary, CalculationEngine engine, IStatusAggregates aggregates, Avalonia.Controls.Control owner)
{
    private readonly CircularReferenceReport _circularReport = new();
    private readonly StatusSegment _circular = status.Register("ledger.circular", StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Sheets);

    private readonly StatusSegment _summary = status.Register("ledger.summary", StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Sheets);
    private readonly StatusSegment _mode = status.Register("ledger.mode", StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Sheets);
    private LedgerEntryMode _shownMode;
    private Worksheet? _sheet;
    private IStatusAggregates _aggregates = aggregates;

    private static readonly StatusAggregate[] Order =
        [StatusAggregate.Average, StatusAggregate.Count, StatusAggregate.NumericalCount, StatusAggregate.Minimum, StatusAggregate.Maximum, StatusAggregate.Sum];

    public IStatusAggregates Aggregates
    {
        get => _aggregates;
        set => _aggregates = value ?? throw new ArgumentNullException(nameof(value));
    }

    private void ShowOptions(IReadOnlyList<StatusSegmentOption> options)
    {
        _summary.Options = options;
        _mode.Options = options;
    }

    private IReadOnlyList<StatusSegmentOption> AggregateOptions() =>
        [.. Order.Select(aggregate => new StatusSegmentOption(
            texts["status.aggregate." + Key(aggregate)],
            () => _aggregates.Shown.HasFlag(aggregate),
            () =>
            {
                _aggregates.Toggle(aggregate);
                if (_sheet is { } sheet) UpdateSummary(sheet);
            }))];

    private static string Key(StatusAggregate aggregate) => char.ToLowerInvariant(aggregate.ToString()[0]) + aggregate.ToString()[1..];

    private bool _listening;

    private bool _refreshPending;

    public void Show(Worksheet? sheet)
    {
        using var writing = Writing();
        if (!_listening)
        {
            engine.Recalculated += OnRecalculated;
            _listening = true;
        }
        ShowOptions(AggregateOptions());
        _summary.IsVisible = true;
        ShowMode(_shownMode);
        if (sheet is not null) UpdateSummary(sheet);
    }

    public void Hide()
    {
        using var writing = Writing();
        if (_listening)
        {
            engine.Recalculated -= OnRecalculated;
            _listening = false;
        }
        ShowOptions([]);
        _sheet = null;
        _summary.IsVisible = false;
        _mode.IsVisible = false;
        _circular.IsVisible = false;
    }

    public void ShowMode(LedgerEntryMode mode)
    {
        using var writing = Writing();
        _shownMode = mode;
        _mode.Text = texts["ledger.mode." + mode.ToString().ToLowerInvariant()];
        _mode.AccessibleName = _mode.Text;
        _mode.IsVisible = true;
    }

    public void UpdateSummary(Worksheet sheet)
    {
        using var writing = Writing();
        _sheet = sheet;
        UpdateCircular();
        if (selection.IsSingleCell)
        {
            _summary.Text = string.Empty;
            return;
        }

        var totals = summary.Summarize(sheet, selection.Range);

        var shown = _aggregates.Shown;
        var parts = new List<string>();
        foreach (var aggregate in Order.Where(aggregate => shown.HasFlag(aggregate)))
        {
            var numeric = aggregate is StatusAggregate.Average or StatusAggregate.Minimum or StatusAggregate.Maximum or StatusAggregate.Sum;
            if (numeric && totals.Numbers == 0) continue;
            object value = aggregate switch
            {
                StatusAggregate.Average => totals.Average,
                StatusAggregate.Count => totals.Filled,
                StatusAggregate.NumericalCount => totals.Numbers,
                StatusAggregate.Minimum => totals.Minimum,
                StatusAggregate.Maximum => totals.Maximum,
                _ => totals.Sum,
            };
            parts.Add(texts.Format("status.aggregate." + Key(aggregate) + ".value", value));
        }

        _summary.Text = string.Join("   ", parts);
    }

    private void OnRecalculated(object? sender, EventArgs e)
    {
        if (_refreshPending) return;
        _refreshPending = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            _refreshPending = false;
            if (_listening) UpdateCircular();
        });
    }

    private void UpdateCircular()
    {
        using var writing = Writing();
        var first = _circularReport.FirstCell(engine);
        _circular.Text = first is null ? string.Empty : texts.Format("status.circular", first);
        _circular.IsVisible = first is not null;
    }

    private IDisposable Writing() => status.WritingFor(Avalonia.Controls.TopLevel.GetTopLevel(owner));
}
