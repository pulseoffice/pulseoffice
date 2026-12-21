using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class LedgerCellEditing : IFormulaVocabulary
{
    private readonly Workbook _workbook;
    private readonly CalculationEngine _engine;
    private readonly SheetGridView _grid;
    private readonly SheetSelection _selection;
    private readonly Canvas _overlay;
    private readonly IStatusBarService _status;
    private readonly ITextCatalog _texts;
    private readonly LedgerCellWriter _writer;
    private readonly Engine.Operations.IDataValidator? _validator;
    private readonly Engine.Operations.IAutoInput _autoInput;

    private bool _updatingFromSelection;
    private SheetCell? _formulaTarget;
    private CellAddress _editingAddress;
    private Rect _editedCell;
    private int _editingSheet;
    private bool _suggesting;
    private bool _crossSheet;
    private bool _barPointMode;
    private string? _namesLanguage;
    private IReadOnlyList<string> _functionNames = [];
    private Dictionary<string, string> _canonicalNames = new(StringComparer.OrdinalIgnoreCase);
    private int _typedLength;
    private string? _shownLanguage;
    private bool _enterMode;
    private string? _pointedText;
    private string? _suggestedText;
    private bool _pointedAway;
    private (int Start, int Length)? _pointed;

    public LedgerCellEditing(
        Workbook workbook, CalculationEngine engine, SheetGridView grid, SheetSelection selection, Canvas overlay,
        IStatusBarService status, ITextCatalog texts, LedgerCellWriter writer,
        Engine.Operations.IDataValidator? validator, Engine.Operations.IAutoInput autoInput)
    {
        _workbook = workbook;
        _engine = engine;
        _grid = grid;
        _selection = selection;
        _overlay = overlay;
        _status = status;
        _texts = texts;
        Choices = new PulseOffice.UI.Controls.Lists.ChoiceListPopup(new PulseOffice.UI.Controls.Lists.ContainsChoiceListFilter(), texts["ledger.choices.search"]);
        _writer = writer;
        _validator = validator;
        _autoInput = autoInput;

        NameBox = new TextBox
        {
            Width = 96,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSize)
            .Sized(TextBox.CornerRadiusProperty, m => new CornerRadius(m.Radius));

        FormulaBox = new TextBox
        {
            Name = "FormulaBar",
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSize)
            .Sized(TextBox.CornerRadiusProperty, m => new CornerRadius(m.Radius));

        Avalonia.Automation.AutomationProperties.SetName(NameBox, _texts["ledger.nameBox"]);
        Avalonia.Automation.AutomationProperties.SetName(FormulaBox, _texts["command.ledger.view.formulaBar.title"]);

        CellEditor = new TextBox
        {
            Padding = new Thickness(2, 0),
            IsVisible = false,
            BorderThickness = new Thickness(2),
        }.Sized(TextBox.FontSizeProperty, m => m.FontSize);

        AnnotatedRange = new PulseOffice.UI.Controls.Text.TextRangeHighlight(CellEditor);
        InputNote = new PulseOffice.UI.Controls.Forms.InputHelpNote("ValidationInputMessage");
        _grid.ViewportMoved += (_, _) => FollowViewport();
        _grid.ZoomChanged += (_, _) => FollowViewport();

        CellEditor.AddHandler(InputElement.KeyDownEvent, OnEditorKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        CellAssist = new LedgerFormulaAssist(CellEditor, this, _texts, () => IsEditing && !_suggesting);
        BarAssist = new LedgerFormulaAssist(FormulaBox, this, _texts, () => _formulaTarget is not null && !_updatingFromSelection && FormulaBox.IsFocused);
        CellEditor.TextChanged += (_, _) =>
        {
            if (CellEditor.Text != _pointedText) _pointed = null;
            ReturnToEditedCell();
            FitEditor();
            Suggest();
            MirrorEditor();
        };
        FormulaBox.AddHandler(InputElement.KeyDownEvent, OnFormulaKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        FormulaBox.TextChanged += (_, _) =>
        {
            if (FormulaBox.Text != _pointedText) _pointed = null;
            if (!_updatingFromSelection && _formulaTarget is null && FormulaBox.IsFocused)
            {
                _formulaTarget = new SheetCell(_grid.SheetIndex, _selection.Active);
                _pointedAway = false;
            }
        };
        FormulaBox.GotFocus += (_, _) => TakeOverEditor();
        NameBox.KeyDown += OnNameBoxKeyDown;
    }

    public event EventHandler? SelectionStale;

    public event EventHandler<int>? SheetRequested;

    public TextBox NameBox { get; }

    public TextBox FormulaBox { get; }

    public TextBox CellEditor { get; }

    public PulseOffice.UI.Controls.Text.TextRangeHighlight AnnotatedRange { get; }

    public bool IsEditing { get; private set; }

    public bool IsIdle => !IsEditing && _formulaTarget is null;

    public LedgerEntryMode Mode =>
        IsIdle ? LedgerEntryMode.Ready
        : _pointed is not null || IsFormulaBarPointing ? LedgerEntryMode.Point
        : IsEditing && _enterMode ? LedgerEntryMode.Enter
        : LedgerEntryMode.Edit;

    public INameBoxResolver Resolver { get; set; } = new NameBoxResolver();

    public ICellEditorFit EditorFit { get; set; } = new CellEditorFit();

    public Engine.Operations.IReferenceCycler References { get; set; } = new Engine.Operations.ReferenceCycler();

    public Engine.Operations.IFormulaPointing Pointing { get; set; } = new Engine.Operations.FormulaPointing();

    public LedgerFormulaAssist CellAssist { get; }

    public LedgerFormulaAssist BarAssist { get; }

    public bool IsCarriedAcrossSheets => _crossSheet && _formulaTarget is not null;

    public bool IsFormulaBarPointing => _barPointMode && _formulaTarget is not null;

    public char ArgumentSeparator => _writer.Formulas?.Punctuation(_writer.Language).Argument ?? ',';

    public IEnumerable<string> Names() => CompletionNames();

    public Engine.Evaluation.Functions.FunctionDefinition? FunctionShownAs(string shown)
    {
        CompletionNames();
        return _canonicalNames.TryGetValue(shown, out var canonical) ? _engine.Functions.Find(canonical) : null;
    }

    private IEnumerable<string> CompletionNames()
    {
        var language = _writer.Language;
        if (_namesLanguage != language)
        {
            _namesLanguage = language;
            _canonicalNames = new(StringComparer.OrdinalIgnoreCase);
            foreach (var function in _engine.Functions.All.Where(function => !function.Name.StartsWith('_')))
                _canonicalNames.TryAdd(_writer.Formulas?.FunctionName(function.Name, language) ?? function.Name, function.Name);
            _functionNames = [.. _canonicalNames.Keys];
        }
        return _functionNames.Concat(_workbook.DefinedNames.Select(name => name.Name));
    }

    public string CanonicalName(string shown)
    {
        CompletionNames();
        return _canonicalNames.GetValueOrDefault(shown, shown);
    }

    public bool TryPoint(CellRange range)
    {
        var box = IsEditing ? CellEditor : _formulaTarget is not null ? FormulaBox : null;
        if (box is null) return false;
        var sheet = IsEditing ? _editingSheet : _formulaTarget!.Value.SheetIndex;
        var reference = sheet == _grid.SheetIndex
            ? range.ToString()
            : Pointing.Qualify(_workbook.Sheets[_grid.SheetIndex].Name, range.ToString());

        var text = box.Text ?? string.Empty;
        int start, length;
        if (_pointed is { } pointed && pointed.Start + pointed.Length <= text.Length) (start, length) = pointed;
        else
        {
            if (box.SelectionStart != box.SelectionEnd || !Pointing.AcceptsReference(text, box.CaretIndex)) return false;
            (start, length) = (box.CaretIndex, 0);
        }

        var placed = Pointing.Place(text, start, length, reference);
        _suggesting = true;
        try
        {
            if (box == FormulaBox) _updatingFromSelection = true;
            box.Text = placed.Text;
            box.CaretIndex = placed.Caret;
        }
        finally
        {
            _updatingFromSelection = false;
            _suggesting = false;
        }

        _typedLength = placed.Text.Length;
        _pointed = (placed.Start, placed.Length);
        _pointedText = placed.Text;
        _pointedAway = true;
        box.Focus();
        return true;
    }

    public bool KeepEntryAcrossSheets()
    {
        var box = IsEditing ? CellEditor : _formulaTarget is not null ? FormulaBox : null;
        if (box is null) return false;
        var text = box.Text ?? string.Empty;
        if (_pointed is null && (box.SelectionStart != box.SelectionEnd || !Pointing.AcceptsReference(text, box.CaretIndex))) return false;
        if (IsEditing) TakeOverEditor();
        _crossSheet = true;
        return true;
    }

    private void ReturnToEditedCell(SheetCell edited)
    {
        var crossed = _crossSheet;
        _crossSheet = false;
        if (!_pointedAway && !crossed) return;
        _pointedAway = false;
        _pointed = null;
        if (edited.SheetIndex != _grid.SheetIndex) SheetRequested?.Invoke(this, edited.SheetIndex);
        _selection.MoveTo(edited.Address);
    }

    private bool PointByKey(KeyEventArgs e)
    {
        var (rows, columns) = e.Key switch
        {
            Key.Left => (0, -1),
            Key.Right => (0, 1),
            Key.Up => (-1, 0),
            Key.Down => (1, 0),
            _ => (0, 0),
        };
        if (rows == 0 && columns == 0) return false;
        if (!_enterMode || (e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None) return false;

        var text = CellEditor.Text ?? string.Empty;
        if (_pointed is not null || Pointing.AcceptsReference(text, CellEditor.CaretIndex))
        {
            _selection.Move(rows, columns, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
            return true;
        }

        if (e.KeyModifiers != KeyModifiers.None) return false;
        var edited = _editingAddress;
        CommitEditor();
        _selection.MoveTo(edited);
        _selection.Move(rows, columns, extend: false);
        _grid.EnsureVisible(_selection.Active);
        _grid.Focus();
        e.Handled = true;
        return true;
    }

    public PulseOffice.UI.Controls.Lists.IChoiceListPopup Choices { get; set; }

    public void ApplyZoom(double zoom) => CellEditor.Sized(TextBox.FontSizeProperty, m => m.FontSize * zoom);

    public void ShowSelection(Worksheet sheet)
    {
        var cell = sheet[_selection.Active];

        _updatingFromSelection = true;
        NameBox.Text = _selection.IsSingleCell
            ? _selection.Active.ToA1()
            : _selection.Range.ToString();
        if (IsCarriedAcrossSheets)
        {
            _updatingFromSelection = false;
            return;
        }

        _formulaTarget = null;
        _crossSheet = false;
        _barPointMode = false;

        FormulaBox.Text = _writer.EditableText(cell, sheet, _selection.Active);
        _shownLanguage = _writer.Language;
        _updatingFromSelection = false;
        AnnounceCell(sheet, cell);
    }

    public bool InsertIntoEntry(string text)
    {
        var box = IsEditing ? CellEditor : _formulaTarget is not null ? FormulaBox : null;
        if (box is null || string.IsNullOrEmpty(text)) return false;

        var current = box.Text ?? string.Empty;
        var start = Math.Clamp(Math.Min(box.SelectionStart, box.SelectionEnd), 0, current.Length);
        var end = Math.Clamp(Math.Max(box.SelectionStart, box.SelectionEnd), 0, current.Length);
        if (start == end) start = end = Math.Clamp(box.CaretIndex, 0, current.Length);

        box.Text = current[..start] + text + current[end..];
        box.CaretIndex = start + text.Length;
        box.SelectionStart = box.SelectionEnd = box.CaretIndex;
        box.Focus();
        return true;
    }

    public void FocusArea(SheetInputArea area)
    {
        if (area == SheetInputArea.NameBox)
        {
            NameBox.Focus(NavigationMethod.Tab);
            NameBox.SelectAll();
        }
        else if (area == SheetInputArea.FormulaBar && FormulaBox.IsEffectivelyVisible)
        {
            FormulaBox.Focus(NavigationMethod.Tab);
            FormulaBox.CaretIndex = FormulaBox.Text?.Length ?? 0;
        }
        else _grid.Focus(NavigationMethod.Tab);
    }

    public void BeginEdit(string? replaceContent)
    {
        if (!_writer.CanEdit()) return;

        _grid.CopyMarquee?.Clear();

        _grid.EnsureVisible(_selection.Active);

        var sheet = _workbook.Sheets[_grid.SheetIndex];
        if (_writer.IsLocked(sheet, _selection.Active))
        {
            _status.Report(_texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var cell = sheet[_selection.Active];
        var bounds = _grid.ActiveCellBounds();

        PlaceEditor(bounds);
        if (replaceContent is null && sheet.Comments.GetValueOrDefault(_selection.Active)?.AnnotatedText is { } annotated)
            AnnotatedRange.Show(annotated.Start, annotated.Length);
        else AnnotatedRange.Hide();

        _suggesting = true;
        CellEditor.Text = replaceContent
            ?? _writer.EditableText(cell, sheet, _selection.Active);
        _suggesting = false;
        _typedLength = CellEditor.Text?.Length ?? 0;
        _shownLanguage = _writer.Language;

        _editingAddress = _selection.Active;
        _editingSheet = _grid.SheetIndex;
        _enterMode = replaceContent is not null;
        _pointed = null;
        _pointedAway = false;
        _suggestedText = null;
        IsEditing = true;
        FollowViewport();
        _overlay.IsHitTestVisible = true;
        FitEditor();
        CellEditor.IsVisible = true;
        CellEditor.Focus();
        CellEditor.CaretIndex = CellEditor.Text?.Length ?? 0;
        MirrorEditor();
    }

    private void PlaceEditor(Rect cell)
    {
        _editedCell = cell;
        foreach (var part in new Control[] { CellEditor, AnnotatedRange })
        {
            Canvas.SetLeft(part, cell.X);
            Canvas.SetTop(part, cell.Y);
        }
        var shown = _grid.ShowsCell(_editingAddress) || !IsEditing;
        CellEditor.Opacity = AnnotatedRange.Opacity = shown ? 1 : 0;
        CellEditor.IsHitTestVisible = shown;
    }

    private void FollowViewport()
    {
        if (IsEditing && _editingSheet == _grid.SheetIndex) PlaceEditor(_grid.CellBounds(_editingAddress));
    }

    private void ReturnToEditedCell()
    {
        if (IsEditing && _editingSheet == _grid.SheetIndex && !_grid.ShowsCell(_editingAddress)) _grid.EnsureVisible(_editingAddress);
    }

    private void FitEditor()
    {
        if (!IsEditing || _editingSheet < 0 || _editingSheet >= _workbook.Sheets.Count) return;
        var keepsColumn = CellEditor.Text?.StartsWith('=') != true
                          && _workbook.Styles.Get(_workbook.Sheets[_editingSheet].StyleIdAt(_editingAddress)).WrapText;
        var box = EditorFit.Fit(CellEditor, _editedCell, _grid.Bounds.Size, keepsColumn);
        CellEditor.TextWrapping = box.Wraps ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap;
        (CellEditor.Width, CellEditor.Height) = (box.Size.Width, box.Size.Height);
        (AnnotatedRange.Width, AnnotatedRange.Height) = (box.Size.Width, box.Size.Height);
    }

    public void FollowLanguage()
    {
        var language = _writer.Language;
        if (_shownLanguage is not { } from || from == language) return;
        _shownLanguage = language;

        if (IsEditing)
        {
            _suggesting = true;
            CellEditor.Text = _writer.Translated(CellEditor.Text ?? string.Empty, from);
            _suggesting = false;
            _typedLength = CellEditor.Text?.Length ?? 0;
            CellEditor.CaretIndex = CellEditor.Text?.Length ?? 0;
            MirrorEditor();
        }
        else if (_formulaTarget is not null)
        {
            _updatingFromSelection = true;
            FormulaBox.Text = _writer.Translated(FormulaBox.Text ?? string.Empty, from);
            _updatingFromSelection = false;
            FormulaBox.CaretIndex = FormulaBox.Text?.Length ?? 0;
        }
    }

    public void CommitEditor()
    {
        if (!IsEditing) return;

        var text = CellEditor.Text ?? string.Empty;
        var address = _editingAddress;

        IsEditing = false;
        CellEditor.IsVisible = false;
        CellAssist.Hide();
        _overlay.IsHitTestVisible = false;

        _writer.Write(text, address, _editingSheet);
    }

    public void CommitFormulaBar()
    {
        if (_formulaTarget is null) return;
        Commit();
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
        if (IsEditing) CommitEditor();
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

    public PulseOffice.UI.Controls.Forms.InputHelpNote InputNote { get; }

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

    private void AnnounceCell(Worksheet sheet, Cell cell)
    {
        var shown = _grid.PresentedText(_selection.Active);
        var place = _selection.IsSingleCell ? _selection.Active.ToA1() : _selection.Range.ToString();
        var name = _texts.Format("ledger.grid.accessibleName", sheet.Name, place, shown.Length > 0 ? shown : _texts["ledger.grid.accessibleEmpty"]);
        Avalonia.Automation.AutomationProperties.SetName(_grid, name);
        Avalonia.Automation.AutomationProperties.SetHelpText(_grid, cell.HasFormula ? _writer.EditableText(cell, sheet, _selection.Active) : string.Empty);
        Avalonia.Automation.AutomationProperties.SetName(CellEditor, _texts.Format("ledger.grid.editorName", place));
    }

    private void Suggest()
    {
        if (_suggesting || !IsEditing || CellEditor.Text == _suggestedText) return;

        var typed = CellEditor.Text ?? string.Empty;
        var grew = typed.Length > _typedLength;
        _typedLength = typed.Length;

        if (!grew || typed.Length == 0) return;
        if (CellEditor.CaretIndex != typed.Length) return;

        if (_editingSheet < 0 || _editingSheet >= _workbook.Sheets.Count) return;
        var sheet = _workbook.Sheets[_editingSheet];

        if (typed.StartsWith('=')) return;

        if (_autoInput.Complete(sheet, _editingAddress, typed) is not { } completion) return;

        _suggesting = true;

        try
        {
            CellEditor.Text = completion;
            CellEditor.SelectionStart = typed.Length;
            CellEditor.SelectionEnd = completion.Length;
        }
        finally
        {
            _suggesting = false;
        }
        _suggestedText = completion;
    }

    private void MirrorEditor()
    {
        if (!IsEditing) return;

        _updatingFromSelection = true;
        FormulaBox.Text = CellEditor.Text;
        _updatingFromSelection = false;
    }

    private void InsertLineBreak(TextBox box)
    {
        var text = box.Text ?? string.Empty;
        var start = Math.Min(box.SelectionStart, box.SelectionEnd);
        var end = Math.Max(box.SelectionStart, box.SelectionEnd);
        box.Text = string.Concat(text.AsSpan(0, start), "\n", text.AsSpan(end));
        box.CaretIndex = start + 1;
    }

    private void FillSelection(SheetCell edited)
    {
        var text = CellEditor.Text ?? string.Empty;
        var range = _selection.Range;
        EndEdit();
        _writer.Fill(text, range, edited.Address, edited.SheetIndex);
        ReturnToEditedCell(edited);
        _grid.Focus();
    }

    private void EndEdit()
    {
        IsEditing = false;
        CellAssist.Hide();
        CellEditor.IsVisible = false;
        _overlay.IsHitTestVisible = false;
        SelectionStale?.Invoke(this, EventArgs.Empty);
        _grid.Focus();
    }

    private bool CycleReference(TextBox box, KeyEventArgs e)
    {
        if (e.Key != Key.F4 || e.KeyModifiers != KeyModifiers.None) return false;
        var text = box.Text ?? string.Empty;
        if (!text.StartsWith('=')) return false;

        var cycled = References.CycleAt(text, box.CaretIndex);
        box.Text = cycled.Text;
        box.CaretIndex = Math.Clamp(cycled.Caret, 0, cycled.Text.Length);
        e.Handled = true;
        return true;
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (CellAssist.HandleKey(e)) return;
        if (CycleReference(CellEditor, e)) return;
        if (PointByKey(e)) return;

        var edited = new SheetCell(_editingSheet, _editingAddress);
        switch (e.Key)
        {
            case Key.F2 when e.KeyModifiers == KeyModifiers.None:
                _enterMode = !_enterMode;
                _pointed = null;
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers.HasFlag(KeyModifiers.Alt):
                InsertLineBreak(CellEditor);
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers.HasFlag(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary) && !_selection.IsSingleCell:
                FillSelection(edited);
                e.Handled = true;
                break;

            case Key.Enter:
                CommitEditor();
                if (IsEditing)
                {
                    e.Handled = true;
                    break;
                }

                ReturnToEditedCell(edited);
                AdvanceOnEnter(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                _grid.EnsureVisible(_selection.Active);
                _grid.Focus();
                e.Handled = true;
                break;

            case Key.Tab:
                CommitEditor();
                if (IsEditing)
                {
                    e.Handled = true;
                    break;
                }

                ReturnToEditedCell(edited);
                _selection.Advance(byRow: false, backwards: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                _grid.EnsureVisible(_selection.Active);
                _grid.Focus();
                e.Handled = true;
                break;

            case Key.Escape:

                EndEdit();
                ReturnToEditedCell(edited);
                e.Handled = true;
                break;
        }
    }

    private void AdvanceOnEnter(bool reversed)
    {
        if (EnterStep.Of(_grid.EnterMove.Direction, reversed) is { } step) _selection.Advance(step.ByRow, step.Backwards);
    }

    private void OnFormulaKeyDown(object? sender, KeyEventArgs e)
    {
        if (_updatingFromSelection) return;
        if (BarAssist.HandleKey(e)) return;
        if (CycleReference(FormulaBox, e)) return;
        if (PointAcrossSheetsByKey(e)) return;

        var edited = _formulaTarget ?? new SheetCell(_grid.SheetIndex, _selection.Active);
        switch (e.Key)
        {
            case Key.F2 when e.KeyModifiers == KeyModifiers.None:
                _formulaTarget ??= edited;
                _barPointMode = !_barPointMode;
                _pointed = null;
                e.Handled = true;
                break;

            case Key.Enter:
                CommitFormulaBar();
                if (IsEditing)
                {
                    e.Handled = true;
                    break;
                }

                ReturnToEditedCell(edited);
                AdvanceOnEnter(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                _grid.EnsureVisible(_selection.Active);
                _grid.Focus();
                e.Handled = true;
                break;

            case Key.Escape:

                _formulaTarget = null;
                _barPointMode = false;
                BarAssist.Hide();
                ReturnToEditedCell(edited);
                SelectionStale?.Invoke(this, EventArgs.Empty);
                _grid.Focus();
                e.Handled = true;
                break;
        }
    }

    private void OnNameBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        if (!GoTo(NameBox.Text ?? string.Empty)) SelectionStale?.Invoke(this, EventArgs.Empty);

        e.Handled = true;
    }

    public bool GoTo(string reference)
    {
        if (Resolver.Resolve(reference, _workbook, _grid.SheetIndex) is not { } target) return false;
        if (target.SheetIndex != _grid.SheetIndex) SheetRequested?.Invoke(this, target.SheetIndex);
        _selection.MoveTo(target.Range.Start);
        if (!target.Range.IsSingleCell) _selection.ExtendTo(target.Range.End);
        _grid.EnsureVisible(target.Range.Start);
        _grid.Focus();
        return true;
    }

    private void Commit()
    {
        var target = _formulaTarget ?? new SheetCell(_grid.SheetIndex, _selection.Active);
        _formulaTarget = null;
        _barPointMode = false;
        BarAssist.Hide();
        _writer.Write(FormulaBox.Text ?? string.Empty, target.Address, target.SheetIndex);
    }

    private bool PointAcrossSheetsByKey(KeyEventArgs e)
    {
        if ((e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None) return false;
        if (!_crossSheet && !(IsFormulaBarPointing
            && (_pointed is not null || Pointing.AcceptsReference(FormulaBox.Text ?? string.Empty, FormulaBox.CaretIndex)))) return false;
        var (rows, columns) = e.Key switch
        {
            Key.Left => (0, -1),
            Key.Right => (0, 1),
            Key.Up => (-1, 0),
            Key.Down => (1, 0),
            _ => (0, 0),
        };
        if (rows == 0 && columns == 0) return false;
        _selection.Move(rows, columns, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Handled = true;
        return true;
    }

    private void TakeOverEditor()
    {
        if (!IsEditing) return;

        var text = CellEditor.Text ?? string.Empty;
        var caret = CellEditor.CaretIndex;
        IsEditing = false;
        CellEditor.IsVisible = false;
        CellAssist.Hide();
        _overlay.IsHitTestVisible = false;

        _updatingFromSelection = true;
        FormulaBox.Text = text;
        _updatingFromSelection = false;
        _formulaTarget = new SheetCell(_editingSheet, _editingAddress);
        FormulaBox.CaretIndex = Math.Clamp(caret, 0, text.Length);
        FormulaBox.Focus();
    }
}
