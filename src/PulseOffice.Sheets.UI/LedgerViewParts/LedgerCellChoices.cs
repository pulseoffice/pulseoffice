using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerCellChoices(
    Workbook workbook, CalculationEngine engine, SheetGridView grid, SheetSelection selection, ITextCatalog texts, LedgerCellWriter writer,
    Engine.Operations.IDataValidator? validator, Engine.Operations.IAutoInput autoInput, Action settleEditor)
{
    private readonly Workbook _workbook = workbook;
    private readonly CalculationEngine _engine = engine;
    private readonly SheetGridView _grid = grid;
    private readonly SheetSelection _selection = selection;
    private readonly LedgerCellWriter _writer = writer;
    private readonly Engine.Operations.IDataValidator? _validator = validator;
    private readonly Engine.Operations.IAutoInput _autoInput = autoInput;
    private readonly Action _settleEditor = settleEditor;

    public event EventHandler? SelectionStale;

    public PulseOffice.UI.Controls.Lists.IChoiceListPopup Choices { get; set; } =
        new PulseOffice.UI.Controls.Lists.ChoiceListPopup(new PulseOffice.UI.Controls.Lists.ContainsChoiceListFilter(), texts["ledger.choices.search"]);

    public void Attach(Control host, Canvas overlay)
    {
        overlay.Children.Add(InputNote.Box);
        _grid.ViewportMoved += (_, _) => AnnounceInputMessage();
        _grid.ChoicesAvailable = HasChoices;
        _grid.ChoicesRequested += (_, address) => ShowChoices(address);
        host.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (Choices.IsOpen && args.KeyModifiers == KeyModifiers.None && Choices.HandleKey(args.Key)) args.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    public IPivotPageChoices? PivotPages
    {
        get;
        set
        {
            field = value;
            _grid.StandingChoices = StandingChoices;
        }
    }

    public bool HasChoices(CellAddress address) => ListRuleAt(address) is not null || PivotPageAt(address) is not null;

    public IEnumerable<CellAddress> StandingChoices() =>
        PivotPages?.Cells(_workbook, _workbook.Sheets[_grid.SheetIndex]).Select(cell => cell.Address) ?? [];

    private PivotPageCell? PivotPageAt(CellAddress address) =>
        PivotPages?.Cells(_workbook, _workbook.Sheets[_grid.SheetIndex]).FirstOrDefault(cell => cell.Address == address);

    public void ShowChoices(CellAddress address)
    {
        _settleEditor();
        var sheet = _workbook.Sheets[_grid.SheetIndex];
        var page = PivotPageAt(address);
        var choices = page is not null ? PivotPages!.Labels(_workbook, page)
            : ListRuleAt(address) is { } rule && _validator is not null
            ? _validator.ChoicesOf(_engine, _grid.SheetIndex, rule)
            : _autoInput.Choices(sheet, address);
        if (choices.Count == 0) return;

        var target = new SheetCell(_grid.SheetIndex, address);
        var current = sheet[address].Value is { IsEmpty: false } value ? value.ToString() : null;
        InputNote.Hide();
        Choices.Show(_grid, _grid.ActiveCellBounds(), choices, current, chosen =>
        {
            if (page is null) _writer.Write(chosen, target.Address, target.SheetIndex);
            else PivotPages!.Choose(_workbook, page, chosen);
            SelectionStale?.Invoke(this, EventArgs.Empty);
        }, () =>
        {
            AnnounceInputMessage();
            _grid.Focus();
        });
    }

    public PulseOffice.UI.Controls.Forms.InputHelpNote InputNote { get; } = new("ValidationInputMessage");

    public void AnnounceInputMessage()
    {
        if (!Choices.IsOpen && InputMessageParts(_selection.Active) is { } parts && _grid.ActiveCellBounds() is { Width: > 0 } bounds)
            InputNote.Show(parts.Title, parts.Message, bounds);
        else InputNote.Hide();
    }

    private (string Title, string Message)? InputMessageParts(CellAddress address)
    {
        if (_validator?.RuleAt(_workbook.Sheets[_grid.SheetIndex], address) is not { ShowInputMessage: true } rule) return null;
        var title = rule.InputTitle?.Trim() ?? string.Empty;
        var message = rule.InputMessage?.Trim() ?? string.Empty;
        return title.Length == 0 && message.Length == 0 ? null : (title, message);
    }

    private DataValidation? ListRuleAt(CellAddress address) =>
        _validator?.RuleAt(_workbook.Sheets[_grid.SheetIndex], address) is { Kind: ValidationKind.List, ShowDropdown: true } rule ? rule : null;
}
