using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed record SolverChoice(SolverDraftReading Reading, bool Solve);

public sealed record SolverViewSources(IReferenceSource Cell, IReferenceSource Ranges, IReferenceSource Range, IReferenceSource Operand);

public sealed class SolverView : LedgerDialogView
{
    private const double OptionsWidth = 330;

    private readonly Func<SolverDraft, SolverDraftReading> _read;
    private readonly IReadOnlyDictionary<string, string> _otherSettings;
    private readonly DialogRow _targetRow;
    private readonly TextBlock _about;
    private readonly Dictionary<string, (SolverOptionField Field, SolverMethod[] Methods)> _numbers = [];
    private readonly Dictionary<string, (CheckBox Box, SolverMethod[] Methods)> _checks = [];
    private readonly SolverMethod[] _all = [SolverMethod.Nonlinear, SolverMethod.Linear, SolverMethod.Evolutionary];
    private bool _refreshing;

    public SolverView(LedgerDialogKit kit, SolverDraft draft, SolverViewSources sources, Func<SolverDraft, SolverDraftReading> read)
        : base(kit, "analysis.solver.explanation")
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(sources);
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _otherSettings = draft.OtherSettings;

        Objective = new RangeFieldControl(new RangeField("objective", kit["analysis.objectiveCell"], draft.Objective, sources.Cell) { Optional = true }, kit.Texts);
        Goal = kit.Choices("analysis.goal",
            [("maximum", "solver.goal.maximum", "analysis.goal.maximum"), ("minimum", "solver.goal.minimum", "analysis.goal.minimum"), ("value", "solver.goal.value", "analysis.goal.value")],
            (int)draft.Goal, showLabels: true, columns: 3);
        Target = NumberBox(draft.Target, 140);
        Variables = new RangeFieldControl(new RangeField("variables", kit["analysis.variableCells"], draft.Variables, sources.Ranges) { Placeholder = "A1:A3" }, kit.Texts);
        Constraints = new SolverConstraintsEditor(kit.Texts, sources.Range, sources.Operand, draft.Constraints);

        var what = Layout.AddSection(kit["solver.section.model"]);
        what.Add(kit["analysis.objectiveCell"], Objective);
        what.Add(kit["analysis.goal"], Goal);
        _targetRow = what.Add(kit["analysis.target"], Target);
        what.Add(kit["analysis.variableCells"], Variables);
        var limits = Layout.AddSection(kit["analysis.constraints"]);
        limits.Add(null, Constraints, DialogRowKind.Wide);

        Method = new ComboBox
        {
            ItemsSource = _all.Select(method => kit[$"solver.method.{method}"]).ToList(),
            SelectedIndex = (int)draft.Method,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Avalonia.Automation.AutomationProperties.SetName(Method, kit["solver.method"]);
        _about = kit.Note();
        Reset = new Button { Content = kit["solver.option.reset"], HorizontalAlignment = HorizontalAlignment.Left };
        Reset.Classes.Add("dialogQuiet");
        Layout.Preview = PreviewPane("solver.method", OptionsWidth, [Method, _about, kit.Caption("solver.section.options"), .. Options(draft.Options), Reset]);

        Finish("solver.confirm", limits, "solver.save", Save);

        Objective.TextChanged += (_, _) => Refresh();
        Goal.SelectionChanged += (_, _) => Refresh();
        Target.TextChanged += (_, _) => Refresh();
        Variables.TextChanged += (_, _) => Refresh();
        Constraints.RowsChanged += (_, _) => Refresh();
        Method.SelectionChanged += (_, _) => Refresh();
        Reset.Click += (_, _) => ResetOptions();
        Refresh();
    }

    public RangeFieldControl Objective { get; }

    public IconChoiceGroup Goal { get; }

    public TextBox Target { get; }

    public RangeFieldControl Variables { get; }

    public SolverConstraintsEditor Constraints { get; }

    public ComboBox Method { get; }

    public Button Reset { get; }

    public SolverOptionField Number(string key) => _numbers[key].Field;

    public CheckBox Check(string key) => _checks[key].Box;

    private SolverMethod SelectedMethod => _all[Math.Max(Method.SelectedIndex, 0)];

    public SolverDraft? Draft => ReadNumber(Target) is not { } target || Read() is not { } options ? null
        : new SolverDraft(Objective.Text, (SolverGoal)Math.Max(Goal.SelectedIndex, 0), target, Variables.Text, Constraints.Rows, SelectedMethod, options)
        {
            OtherSettings = _otherSettings,
        };

    protected override object? Result() => Draft is { } draft && _read(draft) is { Request: not null } reading ? new SolverChoice(reading, Solve: true) : null;

    private void Save()
    {
        if (Draft is not { } draft) return;
        var reading = _read(draft);
        if (draft.IsBlank || reading.Model is not null) Complete(new SolverChoice(reading, Solve: false));
    }

    private IEnumerable<Control> Options(SolverOptions options)
    {
        SolverMethod nonlinear = SolverMethod.Nonlinear, linear = SolverMethod.Linear, evolutionary = SolverMethod.Evolutionary;
        yield return Flag("nonNegative", options.NonNegative, _all);
        yield return Flag("scaling", options.AutomaticScaling, nonlinear, linear);
        yield return Flag("central", options.CentralDerivatives, nonlinear);
        yield return Flag("multiStart", options.MultiStart, nonlinear);
        yield return Amount("seconds", new SolverOptionBounds(1, int.MaxValue, Whole: true), options.MaximumSeconds, _all);
        yield return Amount("iterations", new SolverOptionBounds(1, int.MaxValue, Whole: true), options.MaximumIterations, _all);
        yield return Amount("precision", new SolverOptionBounds(1e-12, 0.1), options.Precision, _all);
        yield return Amount("convergence", new SolverOptionBounds(0, 1), options.Convergence, nonlinear, evolutionary);
        yield return Amount("integerTolerance", new SolverOptionBounds(0, 1, Scale: 100), options.IntegerTolerance, nonlinear, linear);
        yield return Amount("population", new SolverOptionBounds(5, 1000, Whole: true), options.PopulationSize, nonlinear, evolutionary);
        yield return Amount("mutation", new SolverOptionBounds(0, 1, Scale: 100), options.MutationRate, evolutionary);
        yield return Amount("seed", new SolverOptionBounds(0, int.MaxValue, Whole: true), options.RandomSeed, nonlinear, evolutionary);
        yield return Amount("stall", new SolverOptionBounds(1, int.MaxValue, Whole: true), options.StallSeconds, evolutionary);
    }

    private CheckBox Flag(string key, bool on, params SolverMethod[] methods)
    {
        var box = Kit.Check($"solver.option.{key}", on);
        box.IsCheckedChanged += (_, _) => Refresh();
        _checks[key] = (box, methods);
        return box;
    }

    private SolverOptionField Amount(string key, SolverOptionBounds bounds, double value, params SolverMethod[] methods)
    {
        var field = new SolverOptionField(Kit.Texts, $"solver.option.{key}", bounds, value);
        field.Changed += (_, _) => Refresh();
        _numbers[key] = (field, methods);
        return field;
    }

    private SolverOptions? Read()
    {
        if (_numbers.Values.Any(entry => entry.Field.IsVisible && entry.Field.Value is null)) return null;
        double Of(string key, double fallback) => Number(key).Value ?? fallback;
        bool On(string key) => Check(key).IsChecked == true;
        var defaults = SolverOptions.Default;
        return new SolverOptions
        {
            NonNegative = On("nonNegative"),
            AutomaticScaling = On("scaling"),
            CentralDerivatives = On("central"),
            MultiStart = On("multiStart"),
            MaximumSeconds = (int)Of("seconds", defaults.MaximumSeconds),
            MaximumIterations = (int)Of("iterations", defaults.MaximumIterations),
            Precision = Of("precision", defaults.Precision),
            Convergence = Of("convergence", defaults.Convergence),
            IntegerTolerance = Of("integerTolerance", defaults.IntegerTolerance),
            PopulationSize = (int)Of("population", defaults.PopulationSize),
            MutationRate = Of("mutation", defaults.MutationRate),
            RandomSeed = (int)Of("seed", defaults.RandomSeed),
            StallSeconds = (int)Of("stall", defaults.StallSeconds),
        };
    }

    private void ResetOptions()
    {
        var defaults = SolverOptions.Default;
        _refreshing = true;
        Check("nonNegative").IsChecked = defaults.NonNegative;
        Check("scaling").IsChecked = defaults.AutomaticScaling;
        Check("central").IsChecked = defaults.CentralDerivatives;
        Check("multiStart").IsChecked = defaults.MultiStart;
        Number("seconds").Show(defaults.MaximumSeconds);
        Number("iterations").Show(defaults.MaximumIterations);
        Number("precision").Show(defaults.Precision);
        Number("convergence").Show(defaults.Convergence);
        Number("integerTolerance").Show(defaults.IntegerTolerance);
        Number("population").Show(defaults.PopulationSize);
        Number("mutation").Show(defaults.MutationRate);
        Number("seed").Show(defaults.RandomSeed);
        Number("stall").Show(defaults.StallSeconds);
        _refreshing = false;
        Refresh();
    }

    private void Refresh()
    {
        if (_refreshing || SecondaryButton is null) return;
        var method = SelectedMethod;
        _targetRow.IsVisible = Goal.SelectedIndex == (int)SolverGoal.Value;
        _about.Text = Kit[$"solver.method.{method}.about"];
        foreach (var (box, methods) in _checks.Values) box.IsVisible = methods.Contains(method);
        foreach (var (key, (field, methods)) in _numbers)
            field.IsVisible = methods.Contains(method)
                && (key is not ("population" or "seed") || method != SolverMethod.Nonlinear || Check("multiStart").IsChecked == true);

        var draft = Draft;
        if (draft is null)
        {
            SecondaryButton.IsEnabled = false;
            Report(Kit["solver.fault.number"]);
            return;
        }

        var reading = _read(draft);
        SecondaryButton.IsEnabled = draft.IsBlank || reading.Model is not null;
        Report(reading.Problem);
    }
}
