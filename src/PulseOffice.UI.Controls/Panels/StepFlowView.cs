using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public sealed record FlowStep(string Title, Control Body)
{
    public Func<Task<bool>>? LeaveAsync { get; init; }

    public Action? Entered { get; init; }

    public Func<bool>? Ready { get; init; }
}

public sealed class StepFlowView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly IReadOnlyList<FlowStep> _steps;
    private readonly Func<Task<object?>> _finish;
    private readonly ITextCatalog _texts;
    private readonly DesignTokens.Metrics _metrics;
    private readonly ContentControl _strip = new();
    private readonly ContentControl _body = new();
    private readonly DialogFooter _footer;
    private readonly Button _back;
    private readonly Button _next;
    private readonly Button _done;
    private bool _moving;

    public StepFlowView(IReadOnlyList<FlowStep> steps, string finishLabel, Func<Task<object?>> finish, ITextCatalog texts,
        InterfaceDensity density = InterfaceDensity.Compact, int start = 0)
    {
        ArgumentNullException.ThrowIfNull(steps);
        if (steps.Count == 0) throw new ArgumentException("A flow needs at least one step.", nameof(steps));
        _steps = steps;
        _finish = finish ?? throw new ArgumentNullException(nameof(finish));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _metrics = DesignTokens.For(density);
        _footer = new DialogFooter(density)
            .WithCancel(texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(texts["dialog.step.back"], () => Go(Current - 1), out _back)
            .WithAction(texts["dialog.step.next"], () => _ = AdvanceAsync(), out _next, primary: true)
            .WithAction(finishLabel, () => _ = FinishAsync(), out _done, primary: true);
        _strip.Margin = new Avalonia.Thickness(0, 0, 0, _metrics.SpacingMedium);
        DockPanel.SetDock(_strip, Dock.Top);
        Content = new DockPanel
        {
            Children =
            {
                _strip,
                new ScrollViewer
                {
                    Content = _body,
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                },
            },
        };
        AddHandler(KeyDownEvent, (_, args) =>
        {
            if (args.Key != Key.Enter || args.KeyModifiers is not (KeyModifiers.Control or KeyModifiers.Meta)) return;
            args.Handled = true;
            if (Current < _steps.Count - 1) _ = AdvanceAsync();
            else _ = FinishAsync();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        KeyDown += (_, args) =>
        {
            if (args.KeyModifiers != KeyModifiers.Alt) return;
            if (args.Key == Key.Left && Current > 0) Go(Current - 1);
            else if (args.Key == Key.Right && Current < _steps.Count - 1) _ = AdvanceAsync();
            else return;
            args.Handled = true;
        };
        Show(Math.Clamp(start, 0, steps.Count - 1));
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer => _footer;

    public int Current { get; private set; }

    public IReadOnlyList<FlowStep> Steps => _steps;

    public StepStrip Strip => (StepStrip)_strip.Content!;

    public bool CanAdvance => _steps[Current].Ready?.Invoke() ?? true;

    public void Go(int step)
    {
        if (_moving) return;
        Show(Math.Clamp(step, 0, _steps.Count - 1));
    }

    public async Task<bool> AdvanceAsync()
    {
        if (_moving || Current >= _steps.Count - 1 || !CanAdvance) return false;
        if (!await LeaveAsync().ConfigureAwait(true)) return false;
        Show(Current + 1);
        return true;
    }

    public void Refresh()
    {
        _next.IsEnabled = CanAdvance;
        _done.IsEnabled = CanAdvance;
    }

    public async Task FinishAsync()
    {
        if (_moving || Current != _steps.Count - 1 || !CanAdvance) return;
        if (!await LeaveAsync().ConfigureAwait(true)) return;
        if (await _finish().ConfigureAwait(true) is { } result) Completed?.Invoke(this, result);
    }

    private async Task<bool> LeaveAsync()
    {
        if (_steps[Current].LeaveAsync is not { } leave) return true;
        _moving = true;
        try
        {
            return await leave().ConfigureAwait(true);
        }
        finally
        {
            _moving = false;
        }
    }

    private void Show(int step)
    {
        Current = step;
        _strip.Content = new StepStrip([.. _steps.Select(entry => entry.Title)], step, _metrics, _texts["dialog.step.accessible"], Go, wrap: true);
        _body.Content = _steps[step].Body;
        AutomationProperties.SetName(this, string.Format(System.Globalization.CultureInfo.CurrentCulture,
            _texts["dialog.step.accessible"], step + 1, _steps.Count, _steps[step].Title));
        _back.IsVisible = step > 0;
        _next.IsVisible = step < _steps.Count - 1;
        _done.IsVisible = step == _steps.Count - 1;
        _next.IsDefault = _next.IsVisible;
        _done.IsDefault = _done.IsVisible;
        _steps[step].Entered?.Invoke();
        Refresh();
    }
}
