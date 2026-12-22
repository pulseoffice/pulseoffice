using System.Globalization;
using System.Text.RegularExpressions;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public interface ISolverNames
{
    bool Claims(string name);

    IReadOnlyList<DefinedName> Write(Workbook workbook, Worksheet sheet);

    SolverModel? Read(Workbook workbook, int sheetIndex, IEnumerable<DefinedName> names);
}

public sealed class SolverNames(ISheetRangeReferences? references = null) : ISolverNames
{
    private const string Prefix = "solver_";
    private const string NativeEngine = "lo_eng";

    private readonly Regex _constraintPart = new(@"^(lhs|rel|rhs)\d+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
    private readonly ISheetRangeReferences _references = references ?? new SheetRangeReferences();

    private readonly (SolverMethod Method, int Code, string[] Engines)[] _methods =
    [
        (SolverMethod.Nonlinear, 1, ["com.sun.star.comp.Calc.SwarmSolver"]),
        (SolverMethod.Linear, 2, ["com.sun.star.comp.Calc.CoinMPSolver", "com.sun.star.comp.Calc.LpsolveSolver"]),
        (SolverMethod.Evolutionary, 3, ["com.sun.star.comp.Calc.NLPSolver.DEPSSolverImpl", "com.sun.star.comp.Calc.NLPSolver.SCOSolverImpl"]),
    ];

    private readonly (ConstraintOperator Operator, int Code, string Text)[] _operators =
    [
        (ConstraintOperator.LessOrEqual, 1, ""), (ConstraintOperator.Equal, 2, ""), (ConstraintOperator.GreaterOrEqual, 3, ""),
        (ConstraintOperator.Integer, 4, "\"integer\""), (ConstraintOperator.Binary, 5, "\"binary\""), (ConstraintOperator.AllDifferent, 6, "\"AllDifferent\""),
    ];

    private readonly HashSet<string> _own = new(StringComparer.OrdinalIgnoreCase)
    {
        "opt", "typ", "val", "adj", "num", "eng", "tim", "itr", "pre", "cvg", "tol", "neg", "scl", "drv", "msl", "ssz", "mrt", "rsd", "mni", "lin", "int", "ver",
    };

    public bool Claims(string name) => name is not null && name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<DefinedName> Write(Workbook workbook, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        if (sheet.Solver is not { } model) return [];

        var names = new List<DefinedName>();
        void Add(string key, string expression) => names.Add(new DefinedName(Prefix + key, expression, sheet.Name));

        if (model.Objective is { } objective) Add("opt", Area(objective, sheet));
        if (model.Variables.Count > 0) Add("adj", string.Join(';', model.Variables.Select(area => Area(area, sheet))));
        Add("typ", model.Goal switch { SolverGoal.Minimum => "2", SolverGoal.Value => "3", _ => "1" });
        Add("val", Number(model.TargetValue));
        Add("num", Number(model.Constraints.Count));
        for (var index = 0; index < model.Constraints.Count; index++)
        {
            var constraint = model.Constraints[index];
            var (_, code, text) = _operators.First(entry => entry.Operator == constraint.Operator);
            Add($"lhs{index + 1}", Area(constraint.Left, sheet));
            Add($"rel{index + 1}", Number(code));
            Add($"rhs{index + 1}", text.Length > 0 ? text : Right(constraint.Right, sheet));
        }

        var method = _methods.First(entry => entry.Method == model.Method);
        Add("eng", Number(method.Code));
        var options = model.Options;
        Add("tim", Number(options.MaximumSeconds));
        Add("itr", Number(options.MaximumIterations));
        Add("pre", Number(options.Precision));
        Add("cvg", Number(options.Convergence));
        Add("tol", Number(options.IntegerTolerance));
        Add("neg", Choice(options.NonNegative));
        Add("scl", Choice(options.AutomaticScaling));
        Add("drv", options.CentralDerivatives ? "2" : "1");
        Add("msl", Choice(options.MultiStart));
        Add("ssz", Number(options.PopulationSize));
        Add("mrt", Number(options.MutationRate));
        Add("rsd", Number(options.RandomSeed));
        Add("mni", Number(options.StallSeconds));
        Add("ver", "3");

        var native = model.OtherSettings.GetValueOrDefault(NativeEngine)?.Trim('"');
        Add(NativeEngine, $"\"{(native is not null && method.Engines.Contains(native) ? native : method.Engines[0])}\"");
        foreach (var (key, value) in model.OtherSettings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            if (key != NativeEngine) Add(key, value);
        return names;
    }

    public SolverModel? Read(Workbook workbook, int sheetIndex, IEnumerable<DefinedName> names)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(names);

        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names) values[name.Name[Prefix.Length..]] = name.Expression.Trim().TrimStart('=');
        if (values.Count == 0) return null;

        var variables = Areas(workbook, sheetIndex, values.GetValueOrDefault("adj"));
        var constraints = Constraints(workbook, sheetIndex, values);
        if (Whole(values, "int", 0) == 1)
            constraints.AddRange(variables.Select(area => new SolverModelConstraint(area, ConstraintOperator.Integer)));

        var defaults = SolverOptions.Default;
        var model = new SolverModel
        {
            Objective = Areas(workbook, sheetIndex, values.GetValueOrDefault("opt")).FirstOrDefault(),
            Goal = Whole(values, "typ", 1) switch { 2 => SolverGoal.Minimum, 3 => SolverGoal.Value, _ => SolverGoal.Maximum },
            TargetValue = Decimal(values, "val", 0),
            Variables = variables,
            Constraints = constraints,
            Method = Method(values),
            Options = new SolverOptions
            {
                MaximumSeconds = Whole(values, "tim", defaults.MaximumSeconds, 1),
                MaximumIterations = Whole(values, "itr", defaults.MaximumIterations, 1),
                Precision = Decimal(values, "pre", defaults.Precision, 1e-12, 1),
                Convergence = Decimal(values, "cvg", defaults.Convergence, 0, 1),
                IntegerTolerance = Decimal(values, "tol", defaults.IntegerTolerance, 0, 1),
                NonNegative = Whole(values, "neg", values.ContainsKey("eng") || values.ContainsKey(NativeEngine) ? 1 : 2) == 1,
                AutomaticScaling = Whole(values, "scl", 1) == 1,
                CentralDerivatives = Whole(values, "drv", 1) == 2,
                MultiStart = Whole(values, "msl", 2) == 1,
                PopulationSize = Whole(values, "ssz", defaults.PopulationSize, 5, 1000),
                MutationRate = Decimal(values, "mrt", defaults.MutationRate, 0, 1),
                RandomSeed = Whole(values, "rsd", 0),
                StallSeconds = Whole(values, "mni", defaults.StallSeconds, 1),
            },
            OtherSettings = values
                .Where(pair => !_own.Contains(pair.Key) && !_constraintPart.IsMatch(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value),
        };
        return model.IsEmpty ? null : model;
    }

    private SolverMethod Method(Dictionary<string, string> values)
    {
        var engine = values.GetValueOrDefault(NativeEngine)?.Trim('"');
        if (engine is not null && _methods.FirstOrDefault(entry => entry.Engines.Contains(engine)) is { Engines: not null } native) return native.Method;
        var code = Whole(values, "eng", Whole(values, "lin", 2) == 1 ? 2 : 1);
        return _methods.FirstOrDefault(entry => entry.Code == code).Method;
    }

    private List<SolverModelConstraint> Constraints(Workbook workbook, int sheetIndex, Dictionary<string, string> values)
    {
        var constraints = new List<SolverModelConstraint>();
        var count = Whole(values, "num", int.MaxValue);
        for (var index = 1; index <= count && values.TryGetValue($"lhs{index}", out var left); index++)
        {
            var code = Whole(values, $"rel{index}", 1);
            if (Areas(workbook, sheetIndex, left) is not [var area, ..]) continue;
            var constraint = new SolverModelConstraint(area, _operators.FirstOrDefault(entry => entry.Code == code).Operator);
            constraints.Add(constraint.ComparesValues
                ? constraint with { Right = Operand(workbook, sheetIndex, values.GetValueOrDefault($"rhs{index}") ?? "0") }
                : constraint);
        }

        return constraints;
    }

    private SolverOperand Operand(Workbook workbook, int sheetIndex, string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? SolverOperand.Of(number)
        : Areas(workbook, sheetIndex, text) is [var area] ? SolverOperand.Of(area)
        : new SolverOperand { Expression = text };

    private List<SolverArea> Areas(Workbook workbook, int sheetIndex, string? text)
    {
        var areas = new List<SolverArea>();
        foreach (var part in Split(text ?? string.Empty))
            if (_references.Parse(workbook, part, sheetIndex) is { } reference)
                areas.Add(new SolverArea(reference.Range, reference.SheetIndex == sheetIndex ? null : workbook.Sheets[reference.SheetIndex].Name));
        return areas;
    }

    private IEnumerable<string> Split(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '(' && ClosingOf(trimmed, 0) == trimmed.Length - 1) trimmed = trimmed[1..^1];
        var quote = '\0';
        var depth = 0;
        var start = 0;
        for (var index = 0; index < trimmed.Length; index++)
        {
            var character = trimmed[index];
            if (quote != '\0')
            {
                if (character == quote) quote = '\0';
                continue;
            }
            if (character is '\'' or '"') quote = character;
            else if (character == '(') depth++;
            else if (character == ')') depth = Math.Max(depth - 1, 0);
            else if (depth == 0 && character is ';' or ',' or '~')
            {
                yield return trimmed[start..index];
                start = index + 1;
            }
        }

        yield return trimmed[start..];
    }

    private int ClosingOf(string text, int open)
    {
        var quote = '\0';
        var depth = 0;
        for (var index = open; index < text.Length; index++)
        {
            var character = text[index];
            if (quote != '\0')
            {
                if (character == quote) quote = '\0';
                continue;
            }
            if (character is '\'' or '"') quote = character;
            else if (character == '(') depth++;
            else if (character == ')' && --depth == 0) return index;
        }
        return -1;
    }

    private string Right(SolverOperand? operand, Worksheet sheet) =>
        operand?.Area is { } area ? Area(area, sheet) : operand?.Expression ?? Number(operand?.Number ?? 0);

    private string Area(SolverArea area, Worksheet sheet)
    {
        var name = (area.Sheet ?? sheet.Name).Replace("'", "''", StringComparison.Ordinal);
        var start = Absolute(area.Range.Start);
        return area.Range.IsSingleCell ? $"'{name}'.{start}" : $"'{name}'.{start}:{Absolute(area.Range.End)}";
    }

    private string Absolute(CellAddress address) => string.Create(CultureInfo.InvariantCulture, $"${CellAddress.ColumnName(address.Column)}${address.Row + 1}");

    private string Choice(bool on) => on ? "1" : "2";

    private string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    private double Decimal(Dictionary<string, string> values, string key, double fallback, double least = double.MinValue, double most = double.MaxValue) =>
        values.TryGetValue(key, out var text) && double.TryParse(text.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? Math.Clamp(number, least, most)
            : fallback;

    private int Whole(Dictionary<string, string> values, string key, int fallback, int least = int.MinValue, int most = int.MaxValue) =>
        (int)Math.Clamp(Math.Round(Decimal(values, key, fallback)), least, most);
}
