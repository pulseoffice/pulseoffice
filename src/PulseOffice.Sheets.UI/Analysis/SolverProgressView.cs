using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed class SolverProgressView : UserControl, IDialogContent, IDialogFooterOwner
{
    private readonly LedgerDialogKit _kit;
    private readonly Action _stop;
    private readonly TextBlock _iteration;
    private readonly TextBlock _best;
    private readonly TextBlock _elapsed;
    private bool _finished;

    public SolverProgressView(LedgerDialogKit kit, Action stop)
    {
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _stop = stop ?? throw new ArgumentNullException(nameof(stop));
        _iteration = Line();
        _best = Line();
        _elapsed = Line();
        var bar = new ProgressBar { IsIndeterminate = true, Height = 6, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(bar, kit["solver.progress.title"]);
        var panel = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        foreach (var child in new Control[] { bar, _iteration, _best, _elapsed, kit.Note(kit["solver.progress.note"]) }) panel.Children.Add(child);
        Content = panel;
        Footer = new DialogFooter().WithAction(kit["solver.progress.stop"], Stop, out var button, primary: true);
        StopButton = button;
        Report(new SolverProgress(0, null, TimeSpan.Zero));
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public Button StopButton { get; }

    public bool CanClose => _finished;

    public string Iteration => _iteration.Text ?? string.Empty;

    public string Best => _best.Text ?? string.Empty;

    public void CloseRefused() => Stop();

    public void Finish()
    {
        _finished = true;
        Completed?.Invoke(this, true);
    }

    public void Report(SolverProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _iteration.Text = _kit.Texts.Format("solver.progress.iteration", value.Iteration);
        _best.Text = value.Best is { } best
            ? _kit.Texts.Format("solver.progress.best", best.ToString("G10", CultureInfo.CurrentCulture))
            : _kit["solver.progress.noBest"];
        _elapsed.Text = _kit.Texts.Format("solver.progress.elapsed", (int)value.Elapsed.TotalSeconds);
    }

    private void Stop()
    {
        StopButton.IsEnabled = false;
        _stop();
    }

    private TextBlock Line() => new TextBlock { TextWrapping = Avalonia.Media.TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
}
