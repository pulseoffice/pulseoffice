using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using PulseOffice.Foundation.Text;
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
    private readonly Engine.Operations.IAutoInput _autoInput;
    private readonly LedgerEntryKeys _keys = new();
    private readonly SelectionText _selectionText = new();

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
    private readonly WordMatching _matching = new();
    private WordTable<string> _canonicalNames = new([], new WordMatching().For(null));
    private int _typedLength;
    private string? _shownLanguage;
    private bool _enterMode;
    private string? _pointedText;
    private string? _suggestedText;
    private bool _pointedAway;
    private (int Start, int Length)? _pointed;

    public LedgerCellEditing(
        Workbook workbook, CalculationEngine engine, SheetGridView grid, SheetSelection selection, Canvas overlay,
        IStatusBarService status, ITextCatalog texts, LedgerCellWriter writer, Engine.Operations.IAutoInput autoInput)
    {
        _workbook = workbook;
        _engine = engine;
        _grid = grid;
        _selection = selection;
        _overlay = overlay;
        _status = status;
        _texts = texts;
        _writer = writer;
        _autoInput = autoInput;

        NameBox = new TextBox
        {
            Width = 96,
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSize)
            .Sized(TextBox.CornerRadiusProperty, m => new CornerRadius(m.Radius))
            .HoldsCode();

        FormulaBox = new TextBox
        {
            Name = "FormulaBar",
            VerticalContentAlignment = VerticalAlignment.Center,
        }
            .Sized(TextBox.FontSizeProperty, m => m.FontSize)
            .Sized(TextBox.CornerRadiusProperty, m => new CornerRadius(m.Radius))
            .HoldsCode();

        var live = new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(_texts);
        live.Name(NameBox, catalog => catalog["ledger.nameBox"]);
        live.Name(FormulaBox, catalog => catalog["command.ledger.view.formulaBar.title"]);

        CellEditor = new TextBox
        {
            Padding = new Thickness(2, 0),
            IsVisible = false,
            MinHeight = 0,
            BorderThickness = new Thickness(2),
        };
        FollowZoom();

        AnnotatedRange = new PulseOffice.UI.Controls.Text.TextRangeHighlight(CellEditor);
        _grid.ViewportMoved += (_, _) => FollowViewport();
        _grid.ZoomChanged += (_, _) =>
        {
            FollowZoom();
            FollowViewport();
        };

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
        FormulaBox.GotFocus += (_, _) => EnterFormulaBar();
        NameBox.KeyDown += OnNameBoxKeyDown;
        _nameBoxClicks = new PulseOffice.UI.Controls.Text.WholeTextOnClick(NameBox);
    }

    public event EventHandler? SelectionStale;

    public event EventHandler<int>? SheetRequested;

    public TextBox NameBox { get; }

    private readonly PulseOffice.UI.Controls.Text.WholeTextOnClick _nameBoxClicks;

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

    public INameBoxDefinition? NameDefinition { get; set; }

    public ICellEditorFit EditorFit { get; set; } = new CellEditorFit();

    public ICellEditorFacing EditorFacing { get; set; } = new CellEditorFacing();

    public Engine.Operations.IReferenceCycler References { get => _keys.References; set => _keys.References = value; }

    public Engine.Operations.IFormulaPointing Pointing { get; set; } = new Engine.Operations.FormulaPointing();

    public LedgerFormulaAssist CellAssist { get; }

    public LedgerFormulaAssist BarAssist { get; }

    public bool IsCarriedAcrossSheets => _crossSheet && _formulaTarget is not null;

    public bool IsFormulaBarPointing => _barPointMode && _formulaTarget is not null;

    public char ArgumentSeparator => _writer.Formulas?.Punctuation(_writer.Language).Argument ?? ',';

    public IWordMatch Match { get; private set; } = new WordMatching().For(null);

    public IEnumerable<string> Names() => CompletionNames();

    public Engine.Evaluation.Functions.FunctionDefinition? FunctionShownAs(string shown)
    {
        CompletionNames();
        return _canonicalNames.TryGet(shown, out var canonical) ? _engine.Functions.Find(canonical) : null;
    }

    private IEnumerable<string> CompletionNames()
    {
        var language = _writer.Language;
        if (_namesLanguage != language)
        {
            _namesLanguage = language;
            Match = _matching.For(language);
            _canonicalNames = new(_engine.Functions.All.Where(function => !function.Name.StartsWith('_'))
                .Select(function => KeyValuePair.Create(_writer.Formulas?.FunctionName(function.Name, language) ?? function.Name, function.Name)), Match);
            _functionNames = [.. _canonicalNames.Words];
        }
        return _functionNames.Concat(_workbook.DefinedNames.Select(name => name.Name));
    }

    public string CanonicalName(string shown)
    {
        CompletionNames();
        return _canonicalNames.TryGet(shown, out var canonical) ? canonical : shown;
    }

    public bool TryPoint()
    {
        var box = IsEditing ? CellEditor : _formulaTarget is not null ? FormulaBox : null;
        if (box is null) return false;
        var sheet = IsEditing ? _editingSheet : _formulaTarget!.Value.SheetIndex;
        var text = box.Text ?? string.Empty;
        int start, length;
        if (_pointed is { } pointed && pointed.Start + pointed.Length <= text.Length) (start, length) = pointed;
        else
        {
            if (box.SelectionStart != box.SelectionEnd || !Pointing.AcceptsReference(text, box.CaretIndex)) return false;
            (start, length) = (box.CaretIndex, 0);
            _selection.KeepCurrentArea();
        }

        var reference = string.Join(ArgumentSeparator, _selection.Areas.Select(area => sheet == _grid.SheetIndex
            ? area.ToString()
            : Pointing.Qualify(_workbook.Sheets[_grid.SheetIndex].Name, area.ToString())));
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
        var (rows, columns) = _keys.ArrowStep(e.Key, _grid.Mirrored);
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
        var settled = CommitEditor();
        _selection.MoveTo(edited);
        if (settled) _selection.Move(rows, columns, extend: false);
        _grid.EnsureVisible(_selection.Active);
        _grid.Focus();
        e.Handled = true;
        return true;
    }

    public void ApplyZoom(double zoom) => CellEditor.Sized(TextBox.FontSizeProperty, m => m.FontSize * zoom);

    public void ShowSelection(Worksheet sheet)
    {
        var cell = sheet[_selection.Active];

        _updatingFromSelection = true;
        NameBox.Text = _selectionText.Of(_selection, ArgumentSeparator);
        if (IsCarriedAcrossSheets)
        {
            _updatingFromSelection = false;
            return;
        }

        _formulaTarget = null;
        _crossSheet = false;
        _barPointMode = false;

        FormulaBox.Text = _writer.BarText(cell, sheet, _selection.Active);
        var spilled = _writer.SpillAnchor(sheet, _selection.Active) is not null;
        FormulaBox.IsReadOnly = spilled;
        FormulaBox.Opacity = spilled ? SpilledFormulaOpacity : 1;
        _shownLanguage = _writer.Language;
        _updatingFromSelection = false;
        AnnounceCell(sheet, cell);
    }

    private const double SpilledFormulaOpacity = 0.55;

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

    public bool EditEntry(string text, int selectionStart, int selectionLength)
    {
        BeginEdit(text);
        if (!IsEditing) return false;
        var length = CellEditor.Text?.Length ?? 0;
        var start = Math.Clamp(selectionStart, 0, length);
        CellEditor.SelectionStart = start;
        CellEditor.SelectionEnd = Math.Clamp(start + selectionLength, start, length);
        return true;
    }

    public bool FocusOpenEditor()
    {
        if (!IsEditing || !CellEditor.IsVisible) return false;

        var start = CellEditor.SelectionStart;
        var end = CellEditor.SelectionEnd;
        CellEditor.Focus();
        CellEditor.SelectionStart = start;
        CellEditor.SelectionEnd = end;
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
        if (_writer.IsLocked(sheet, _selection.Active) && sheet.PasswordRangeAt(_selection.Active) is { } guarded)
        {
            _status.Report(_texts.Format("status.protection.rangePassword", guarded.Title), NotificationSeverity.Warning, LedgerRemedies.UnlockRange);
            return;
        }
        if (_writer.IsLocked(sheet, _selection.Active))
        {
            _status.Report(_texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        if (replaceContent is null && _writer.SpillAnchor(sheet, _selection.Active) is { } anchor)
        {
            _status.Report(_texts.Format("status.spill.editAnchor", anchor.Address.ToA1()), NotificationSeverity.Warning);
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
            Canvas.SetLeft(part, _grid.Mirrored ? cell.Right - (double.IsNaN(CellEditor.Width) ? cell.Width : CellEditor.Width) : cell.X);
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

    private void FollowZoom() =>
        CellEditor.FontSize = PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact).FontSize * _grid.Zoom;

    private void FitEditor()
    {
        if (!IsEditing || _editingSheet < 0 || _editingSheet >= _workbook.Sheets.Count) return;
        var style = _workbook.Styles.Get(_workbook.Sheets[_editingSheet].StyleIdAt(_editingAddress));
        var keepsColumn = CellEditor.Text?.StartsWith('=') != true && style.WrapText;
        var mirrored = _workbook.Sheets[_editingSheet].RightToLeft;
        var room = mirrored ? _editedCell.WithX(_grid.Bounds.Width - _editedCell.Right) : _editedCell;
        var box = EditorFit.Fit(CellEditor, room, _grid.Bounds.Size, keepsColumn);
        CellEditor.TextWrapping = box.Wraps ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap;
        (CellEditor.Width, CellEditor.Height) = (box.Size.Width, box.Size.Height);
        (AnnotatedRange.Width, AnnotatedRange.Height) = (box.Size.Width, box.Size.Height);
        EditorFacing.Turn(CellEditor, style, mirrored);
        if (mirrored) PlaceEditor(_editedCell);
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

    public bool CommitEditor()
    {
        if (!IsEditing) return true;

        var text = CellEditor.Text ?? string.Empty;
        var address = _editingAddress;

        IsEditing = false;
        CellEditor.IsVisible = false;
        CellAssist.Hide();
        _overlay.IsHitTestVisible = false;

        return _writer.Write(text, address, _editingSheet);
    }

    public bool CommitFormulaBar() => _formulaTarget is null || Commit();

    private void AnnounceCell(Worksheet sheet, Cell cell)
    {
        var shown = _grid.PresentedText(_selection.Active);
        var place = _selectionText.Of(_selection, ArgumentSeparator);
        var name = _texts.Format("ledger.grid.accessibleName", sheet.Name, place, shown.Length > 0 ? shown : _texts["ledger.grid.accessibleEmpty"]);
        Avalonia.Automation.AutomationProperties.SetHelpText(_grid, cell.HasFormula || cell.IsPartOfArrayFormula ? _writer.BarText(cell, sheet, _selection.Active) : string.Empty);
        Avalonia.Automation.AutomationProperties.SetName(_grid, name);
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

    private void FillSelection(SheetCell edited)
    {
        var text = CellEditor.Text ?? string.Empty;
        var areas = _selection.DistinctAreas;
        EndEdit();
        _writer.Fill(text, areas, edited.Address, edited.SheetIndex);
        if (IsEditing) return;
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

    private bool EnterArray(KeyEventArgs e, SheetCell edited, TextBox box)
    {
        if (!_keys.IsArrayEntry(e)) return false;
        if (_selection.HasSeveralAreas)
        {
            _status.Report(_texts["status.areas.refused"], NotificationSeverity.Warning);
            e.Handled = true;
            return true;
        }
        var text = box.Text ?? string.Empty;
        var range = _keys.ArrayArea(_workbook, _selection, edited);
        EndEdit();
        (_formulaTarget, _barPointMode) = (null, false);
        BarAssist.Hide();
        _writer.WriteArray(text, range, edited.SheetIndex);
        e.Handled = true;
        if (!IsEditing) ReturnToEditedCell(edited);
        return true;
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        if (CellAssist.HandleKey(e)) return;
        if (_keys.CycleReference(CellEditor, e)) return;
        if (PointByKey(e)) return;

        var edited = new SheetCell(_editingSheet, _editingAddress);
        if (EnterArray(e, edited, CellEditor)) return;
        switch (e.Key)
        {
            case Key.F2 when e.KeyModifiers == KeyModifiers.None:
                _enterMode = !_enterMode;
                _pointed = null;
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers.HasFlag(KeyModifiers.Alt):
                _keys.InsertLineBreak(CellEditor);
                e.Handled = true;
                break;

            case Key.Enter when e.KeyModifiers.HasFlag(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary) && !_selection.IsSingleCell:
                FillSelection(edited);
                e.Handled = true;
                break;

            case Key.Enter:
                var enterSettled = CommitEditor();
                if (IsEditing)
                {
                    e.Handled = true;
                    break;
                }

                ReturnToEditedCell(edited);
                if (enterSettled) AdvanceOnEnter(e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                _grid.EnsureVisible(_selection.Active);
                _grid.Focus();
                e.Handled = true;
                break;

            case Key.Tab:
                var tabSettled = CommitEditor();
                if (IsEditing)
                {
                    e.Handled = true;
                    break;
                }

                ReturnToEditedCell(edited);
                if (tabSettled) _selection.Advance(byRow: false, backwards: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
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
        if (_keys.CycleReference(FormulaBox, e)) return;
        if (PointAcrossSheetsByKey(e)) return;

        var edited = _formulaTarget ?? new SheetCell(_grid.SheetIndex, _selection.Active);
        if (EnterArray(e, edited, FormulaBox)) return;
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

        var typed = NameBox.Text ?? string.Empty;
        if (!GoTo(typed))
        {
            if (NameDefinition?.Define(typed) == true) _grid.Focus();
            SelectionStale?.Invoke(this, EventArgs.Empty);
            if (NameBox.IsFocused)
            {
                NameBox.SelectAll();
                _nameBoxClicks.Rearm();
            }
        }

        e.Handled = true;
    }

    public bool GoToPlace(string place)
    {
        var reference = place.TrimStart('#');
        if (reference.Length == 0) return false;
        if (GoTo(reference)) return true;
        var dot = reference.LastIndexOf('.');
        return dot > 0 && !reference.Contains('!', StringComparison.Ordinal) && GoTo(reference[..dot] + "!" + reference[(dot + 1)..]);
    }

    public bool GoTo(string reference)
    {
        if (Resolver.Resolve(reference, _workbook, _grid.SheetIndex) is not { } target) return false;
        if (target.SheetIndex != _grid.SheetIndex) SheetRequested?.Invoke(this, target.SheetIndex);
        _selection.SelectAreas(target.Areas);
        _grid.EnsureVisible(target.Range.Start);
        _grid.Focus();
        return true;
    }

    private bool Commit()
    {
        var target = _formulaTarget ?? new SheetCell(_grid.SheetIndex, _selection.Active);
        _formulaTarget = null;
        _barPointMode = false;
        BarAssist.Hide();
        return _writer.Write(FormulaBox.Text ?? string.Empty, target.Address, target.SheetIndex);
    }

    private bool PointAcrossSheetsByKey(KeyEventArgs e)
    {
        if ((e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None) return false;
        if (!_crossSheet && !(IsFormulaBarPointing
            && (_pointed is not null || Pointing.AcceptsReference(FormulaBox.Text ?? string.Empty, FormulaBox.CaretIndex)))) return false;
        var (rows, columns) = _keys.ArrowStep(e.Key, _grid.Mirrored);
        if (rows == 0 && columns == 0) return false;
        _selection.Move(rows, columns, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        e.Handled = true;
        return true;
    }

    private void EnterFormulaBar()
    {
        TakeOverEditor();
        var text = FormulaBox.Text ?? string.Empty;
        if (_formulaTarget is not null || _writer.ArrayText.Unbraced(text) is not { } plain || plain.Length == text.Length) return;
        _updatingFromSelection = true;
        FormulaBox.Text = plain;
        _updatingFromSelection = false;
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
