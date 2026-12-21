using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.References;
using PulseOffice.UI.Controls.Rows;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed class SolverOperandSource(Func<string, bool> isValid, IReferencePicker? picker) : IReferenceSource
{
    public bool IsValid(string text) => isValid(text);

    public IReferencePicker? Picker { get; } = picker;
}

public sealed class SolverConstraintsEditor : ConditionRowsEditor<SolverConstraintRow>
{
    private static readonly ConstraintOperator[] Operators = Enum.GetValues<ConstraintOperator>();

    private readonly IReferenceSource _cells;
    private readonly IReferenceSource _values;

    public SolverConstraintsEditor(ITextCatalog texts, IReferenceSource cells, IReferenceSource values, IReadOnlyList<SolverConstraintRow> rows)
        : base(texts, new ConditionRowsLayout(
            ["analysis.constraint.cell", "analysis.constraint.operator", "analysis.constraint.value"],
            "*,*,*", "analysis.constraint.add", "analysis.constraint.empty"))
    {
        _cells = cells ?? throw new ArgumentNullException(nameof(cells));
        _values = values ?? throw new ArgumentNullException(nameof(values));
        Load(rows);
    }

    protected override SolverConstraintRow NewRow() => new(string.Empty, ConstraintOperator.LessOrEqual, string.Empty);

    protected override IConditionRowEditor<SolverConstraintRow> CreateEditor(SolverConstraintRow row) => new Editor(this, row);

    private string Label(ConstraintOperator op) => op switch
    {
        ConstraintOperator.LessOrEqual => "≤",
        ConstraintOperator.Equal => "=",
        ConstraintOperator.GreaterOrEqual => "≥",
        ConstraintOperator.Integer => Texts["analysis.constraint.integer"],
        ConstraintOperator.Binary => Texts["analysis.constraint.binary"],
        _ => Texts["analysis.constraint.allDifferent"],
    };

    private sealed class Editor : IConditionRowEditor<SolverConstraintRow>
    {
        private readonly RangeFieldControl _cell;
        private readonly ComboBox _operator;
        private readonly RangeFieldControl _value;

        public Editor(SolverConstraintsEditor owner, SolverConstraintRow row)
        {
            _cell = new RangeFieldControl(new RangeField("cell", owner.Texts["analysis.constraint.cell"], row.Cell, owner._cells) { Placeholder = "D1:D4" }, owner.Texts);
            _operator = new ComboBox
            {
                ItemsSource = Operators.Select(owner.Label).ToList(),
                SelectedIndex = Array.IndexOf(Operators, row.Operator),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinWidth = 0,
            };
            _value = new RangeFieldControl(new RangeField("value", owner.Texts["analysis.constraint.value"], row.Value, owner._values) { Placeholder = "10" }, owner.Texts)
            {
                IsVisible = row.NeedsValue,
            };
            Avalonia.Automation.AutomationProperties.SetName(_cell, owner.Texts["analysis.constraint.cell"]);
            Avalonia.Automation.AutomationProperties.SetName(_operator, owner.Texts["analysis.constraint.operator"]);
            Avalonia.Automation.AutomationProperties.SetName(_value, owner.Texts["analysis.constraint.value"]);
            _cell.TextChanged += (_, _) => owner.RaiseRowsChanged();
            _value.TextChanged += (_, _) => owner.RaiseRowsChanged();
            _operator.SelectionChanged += (_, _) =>
            {
                _value.IsVisible = Read().NeedsValue;
                owner.RaiseRowsChanged();
            };
            Cells = [_cell, _operator, _value];
        }

        public IReadOnlyList<Control> Cells { get; }

        public Control First => _cell.Input;

        public SolverConstraintRow Read() => new(_cell.Text, Operators[Math.Max(_operator.SelectedIndex, 0)], _value.Text);

        public void Arrange(int position)
        {
        }
    }
}
