using System.Globalization;
using Avalonia.Controls;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed record SolverDecision(bool Keep, IReadOnlyList<SolverReportKind> Reports, bool Back = false);

public sealed class SolverResultView : LedgerDialogView
{
    private readonly Dictionary<SolverReportKind, CheckBox> _reports = [];

    public SolverResultView(LedgerDialogKit kit, SolverOutcome outcome, string? culprit, bool reportsAllowed, IReadOnlyList<SolverReportKind> offered)
        : base(kit, "solver.result.explanation")
    {
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(offered);

        var section = Layout.AddSection(kit["solver.result.section"]);
        Message = new TextBlock
        {
            Text = Text(outcome, culprit),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
        }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(460)).Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        section.Add(null, Message, DialogRowKind.Wide);
        section.Add(null, kit.Note(Summary(outcome)), DialogRowKind.Wide);

        Keep = new RadioButton { Content = kit["solver.result.keep"], IsChecked = outcome.Feasible, GroupName = "solver.values" };
        Restore = new RadioButton { Content = kit["solver.result.restore"], IsChecked = !outcome.Feasible, GroupName = "solver.values" };
        if (outcome.Feasible)
        {
            section.Add(null, Keep, DialogRowKind.Wide);
            section.Add(null, Restore, DialogRowKind.Wide);
            var reports = Layout.AddSection(kit["solver.result.reports"]);
            foreach (var kind in Enum.GetValues<SolverReportKind>())
            {
                var box = kit.Check($"solver.report.{kind}");
                box.IsEnabled = reportsAllowed && offered.Contains(kind);
                _reports[kind] = box;
                reports.Add(null, box, DialogRowKind.Wide);
            }

            if (!reportsAllowed) reports.Add(null, kit.Note(kit["solver.result.structure"]), DialogRowKind.Wide);
            else if (offered.Count < _reports.Count) reports.Add(null, kit.Note(kit["solver.result.reportsNote"]), DialogRowKind.Wide);
        }

        Finish("dialog.confirm", section, "solver.result.back", () => Complete(new SolverDecision(false, [], Back: true)));
    }

    public TextBlock Message { get; }

    public RadioButton Keep { get; }

    public RadioButton Restore { get; }

    public CheckBox ReportBox(SolverReportKind kind) => _reports[kind];

    protected override object? Result() => new SolverDecision(
        Keep.IsChecked == true,
        [.. _reports.Where(pair => pair.Value is { IsEnabled: true, IsChecked: true }).Select(pair => pair.Key)]);

    private string Text(SolverOutcome outcome, string? culprit) => culprit is null
        ? Kit[$"solver.status.{outcome.Status}"]
        : Kit.Texts.Format($"solver.status.{outcome.Status}", culprit);

    private string Summary(SolverOutcome outcome)
    {
        var effort = Kit.Texts.Format("solver.result.effort", outcome.Iterations, outcome.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture));
        if (!outcome.Feasible) return effort;
        return double.IsNaN(outcome.Objective) ? effort
            : Kit.Texts.Format("solver.result.objective", Number(outcome.OriginalObjective), Number(outcome.Objective)) + "\n" + effort;
    }

    private string Number(double value) => double.IsNaN(value) ? "?" : value.ToString("G10", CultureInfo.CurrentCulture);
}
