using PulseOffice.Sheets.Formatting;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed record SheetCellRetry(SheetCell Target, string Text);

internal sealed class LedgerCellWriter(
    Workbook workbook,
    CalculationEngine engine,
    PulseOffice.Document.Commands.UndoStack history,
    IStatusBarService status,
    ITextCatalog texts,
    IDocumentWorkspace workspace,
    SheetGridView grid,
    Engine.Operations.IDataValidator? validator,
    Text.Spelling.IAutoCorrect? autoCorrect,
    Text.Spelling.IAutoCorrectSettings? autoCorrectSettings,
    ISheetSpelling? spelling)
{
    public event EventHandler? SelectionStale;

    public event EventHandler<SheetCellRetry>? RetryRequested;

    public IValidationAlertPrompt? Alerts { get; set; }

    public Engine.Localization.IFormulaLocalization? Formulas { get; set; }

    public Engine.Operations.ICellEditText EditTexts { get; set; } = new Engine.Operations.CellEditText();

    public Formatting.ICellInputRecognizer Inputs { get; set; } = new Formatting.CellInputRecognizer();

    public ICellEntryStyle EntryStyles { get; set; } = new CellEntryStyle();

    public IAnnotatedSpanFollowing AnnotatedSpans { get; set; } = new AnnotatedSpanFollowing();

    public PulseOffice.Shell.ICommandRecorder? Recorder { get; set; }

    public PulseOffice.Sheets.Styling.ITableLookLayer Looks { get; set; } = new PulseOffice.Sheets.Styling.TableLookLayer(new PulseOffice.Document.Tables.TableStylePresets());

    public Engine.Operations.ITableResize Tables { get; set; } = new Engine.Operations.TableResize();

    public IArrayFormulaParts Arrays { get; set; } = new ArrayFormulaParts();

    public Engine.Operations.IArrayFormulaText ArrayText { get; set; } = new Engine.Operations.ArrayFormulaText();

    public Engine.Operations.IImplicitIntersectionText Intersections { get; set; } = new Engine.Operations.ImplicitIntersectionText(engine.Functions);

    public Engine.Operations.IExternalBookLinks ExternalLinks { get; set; } = new Engine.Operations.ExternalBookLinks();

    public Engine.Operations.IWorkbookCheckpoints Checkpoints { get; set; } = new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots());

    private string FormulaLanguage => texts.Language.Tag;

    public string Language => FormulaLanguage;

    public string Translated(string text, string fromLanguage) =>
        Formulas?.Translate(text, fromLanguage, FormulaLanguage) ?? text;

    public string EditableText(Cell cell, Worksheet sheet, CellAddress address) =>
        sheet.FormulaHolder(address) is var holder && holder != address
            ? EditableText(sheet[holder], sheet, holder)
        : SpillAnchor(sheet, address) is { } anchor
            ? EditableText(workbook.Sheets[anchor.SheetIndex][anchor.Address], workbook.Sheets[anchor.SheetIndex], anchor.Address)
        : sheet.Protection.HidesContentOf(workbook.Styles.Get(sheet.StyleIdAt(address)))
            || (cell.HasFormula && sheet.Protection.HidesFormulaOf(workbook.Styles.Get(sheet.StyleIdAt(address)))) ? string.Empty
        : cell.HasFormula
        ? Formulas?.ToDisplay(Shown(cell), FormulaLanguage) ?? Shown(cell)
        : EditTexts.Value(cell.Value, workbook.NumberFormats.CodeOf(workbook.Styles.Get(sheet.StyleIdAt(address)).NumberFormatId), workbook.Calculation.DateEpoch);

    public string BarText(Cell cell, Worksheet sheet, CellAddress address)
    {
        var text = EditableText(cell, sheet, address);
        return text.Length > 0 && cell.IsPartOfArrayFormula ? ArrayText.Braced(text) : text;
    }

    private string Shown(Cell cell) =>
        cell is { ImplicitIntersection: true, IsPartOfArrayFormula: false } ? Intersections.Explicit(cell.Formula!) : cell.Formula!;

    public SheetCell? SpillAnchor(Worksheet sheet, CellAddress address) =>
        workbook.IndexOf(sheet) is var index and >= 0 && engine.SpillOwner(new SheetCell(index, address)) is { } owner && owner != new SheetCell(index, address)
            ? owner
            : null;

    private Cell Stored(SheetCell target)
    {
        var cell = workbook.Sheets[target.SheetIndex][target.Address];
        return engine.IsSpilledInto(target) ? cell with { Formula = null, Value = CellValue.Empty } : cell;
    }

    public bool Write(string text, CellAddress address, int sheetIndex)
    {
        if (sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count) return true;
        var target = new SheetCell(sheetIndex, address);

        var sheet = workbook.Sheets[sheetIndex];
        var previous = sheet[address];

        if (workspace.Active?.IsReadOnly == true)
        {
            status.Report(texts["status.readOnly"], NotificationSeverity.Error, NotificationRemedies.EditMode);
            SelectionStale?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (IsLocked(sheet, address))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            SelectionStale?.Invoke(this, EventArgs.Empty);
            return true;
        }

        if (SplitsArray(sheet, CellRange.Single(address))) return true;

        if (previous is { HasFormula: true, ImplicitIntersection: true } && string.Equals(text, EditableText(previous, sheet, address), StringComparison.Ordinal))
            return true;

        var formula = IsFormula(text) ? Accepted(text, target) : null;
        if (formula is null && IsFormula(text)) return false;
        var content = formula is null
            ? Entered(previous, text, sheet, address)
            : previous with { Formula = formula, ImplicitIntersection = false };

        var outcome = Check(target, content);
        if (outcome.Reported && Alerts is { } alerts && outcome.Rule is { } rule)
        {
            SelectionStale?.Invoke(this, EventArgs.Empty);
            _ = ResolveAsync(alerts, rule, target, content, text);
            return false;
        }

        if (outcome.Reported)
        {
            Report(outcome);
            if (outcome.Blocks)
            {
                SelectionStale?.Invoke(this, EventArgs.Empty);
                return true;
            }
        }

        Commit(target, content);
        return true;
    }

    public void Fill(string text, IReadOnlyList<CellRange> areas, CellAddress origin, int sheetIndex)
    {
        if (areas.Sum(area => area.CellCount) > FillLimit)
        {
            status.Report(texts["status.fill.tooLarge"], NotificationSeverity.Warning);
            return;
        }

        if (sheetIndex >= 0 && sheetIndex < workbook.Sheets.Count && areas.Any(area => SplitsArray(workbook.Sheets[sheetIndex], area))) return;
        var canonical = IsFormula(text) ? Accepted(text, new SheetCell(sheetIndex, origin)) : null;
        if (canonical is null && IsFormula(text)) return;
        using var step = history.BeginTransaction(texts.Format("history.cell.fill", string.Join(' ', areas.Take(4))));
        foreach (var address in areas.SelectMany(area => area.Cells()))
            Write(canonical is null ? text : Shifted(canonical, address.Row - origin.Row, address.Column - origin.Column), address, sheetIndex);
    }

    private const int FillLimit = 100_000;

    public void WriteArray(string text, CellRange range, int sheetIndex)
    {
        if (sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count || !CanEdit()) return;
        text = ArrayText.Unbraced(text);
        if (!IsFormula(text))
        {
            Fill(text, [range], range.Start, sheetIndex);
            return;
        }
        if (range.CellCount > FillLimit)
        {
            status.Report(texts["status.fill.tooLarge"], NotificationSeverity.Warning);
            return;
        }
        var sheet = workbook.Sheets[sheetIndex];
        if (range.Cells().Any(address => IsLocked(sheet, address)))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }
        if (SplitsArray(sheet, range)) return;

        if (Accepted(text, new SheetCell(sheetIndex, range.Start)) is not { } formula) return;
        var owner = engine;
        var before = Checkpoints.Capture(workbook, [sheet]);
        foreach (var (address, cell) in sheet.NonEmptyCellsIn(range).ToList())
            if (cell.HasFormula || !cell.Value.IsEmpty || cell.IsPartOfArrayFormula) owner.SetValue(new SheetCell(sheetIndex, address), CellValue.Empty);
        owner.SetArrayFormula(new SheetCell(sheetIndex, range.Start), range, formula);
        var after = Checkpoints.Capture(workbook, [sheet]);
        history.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts.Format("history.cell.arrayFormula", range.ToString()),
            redo: () => Checkpoints.Restore(owner, workbook, after),
            undo: () => Checkpoints.Restore(owner, workbook, before)));
        grid.Refresh();
        var value = engine.GetValue(new SheetCell(sheetIndex, range.Start));
        if (value.IsError) status.Report($"{range.Start.ToA1()}: {EditTexts.Value(value, "General")}");
    }

    private bool IsFormula(string text) => text.StartsWith('=') && text.Trim().Length > 1;

    private string? Accepted(string text, SheetCell target)
    {
        var entry = Formulas?.Enter(text, FormulaLanguage) ?? new Engine.Localization.FormulaEntry(text, true);
        if (entry.Parses) return entry.Canonical;
        status.Report(texts["status.formula.invalid"], NotificationSeverity.Error);
        RetryRequested?.Invoke(this, new SheetCellRetry(target, text));
        return null;
    }

    public bool SplitsArray(Worksheet sheet, CellRange area)
    {
        if (!Arrays.Splits(sheet, area)) return false;
        status.Report(texts["status.cells.partOfArray"], NotificationSeverity.Error);
        SelectionStale?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private readonly Engine.Operations.FormulaTranslator _translator = new();

    private string Shifted(string canonical, int rowDelta, int columnDelta)
    {
        var moved = _translator.Translate(canonical, rowDelta, columnDelta) ?? canonical;
        return Formulas?.ToDisplay(moved, FormulaLanguage) ?? moved;
    }

    private async Task ResolveAsync(IValidationAlertPrompt alerts, DataValidation rule, SheetCell target, Cell content, string text)
    {
        var answer = await alerts.AskAsync(rule, CancellationToken.None).ConfigureAwait(true);
        if (answer == ValidationAlertAnswer.Accept && target.SheetIndex < workbook.Sheets.Count && workspace.Active?.IsReadOnly != true)
        {
            Commit(target, content);
            SelectionStale?.Invoke(this, EventArgs.Empty);
        }
        else if (answer == ValidationAlertAnswer.Retry)
        {
            RetryRequested?.Invoke(this, new SheetCellRetry(target, text));
        }
    }

    private void Commit(SheetCell target, Cell content)
    {
        var previous = Stored(target);
        var previousFormat = FormatAt(target);
        Restore(engine, target, content);
        RecordWrite(target, previous, workbook.Sheets[target.SheetIndex][target.Address]);
        NoteEntry(target, workbook.Sheets[target.SheetIndex][target.Address], previousFormat);
        if (content.HasFormula || !content.Value.IsEmpty) GrowTable(target);
        if (content.HasFormula) CalculateColumn(target);
        grid.Refresh();

        var value = engine.GetValue(target);
        if (value.IsError && !(content.Formula is { } formula && ExternalLinks.AwaitsSource(workbook, formula)))
            status.Report($"{target.Address.ToA1()}: {EditTexts.Value(value, "General")}");
    }

    private void GrowTable(SheetCell target)
    {
        if (Tables.GrownBy(workbook, target.SheetIndex, target.Address) is not { } grown || workbook.DatabaseRanges.Find(grown.Name) is not { } table) return;
        var owner = engine;
        var sheet = workbook.Sheets[target.SheetIndex];
        var before = Checkpoints.Capture(workbook, [sheet]);
        Tables.Resize(owner, table, grown.Range, column => texts.Format("table.insert.ledger.column", column));
        if (workbook.DatabaseRanges.Find(table.Name) is { } resized) Looks.Lay(workbook, table, resized);
        var after = Checkpoints.Capture(workbook, [sheet]);
        history.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts.Format("history.table.autoExpand", table.Name),
            redo: () => Checkpoints.Restore(owner, workbook, after),
            undo: () => Checkpoints.Restore(owner, workbook, before)));
    }

    private void CalculateColumn(SheetCell target)
    {
        if (Tables.CalculatedBy(workbook, target.SheetIndex, target.Address) is not { } calculated) return;
        var owner = engine;
        var sheet = workbook.Sheets[target.SheetIndex];
        var before = Checkpoints.Capture(workbook, [sheet]);
        Tables.FillCalculatedColumn(owner, calculated, target.Address.Column - calculated.Range.Start.Column);
        var after = Checkpoints.Capture(workbook, [sheet]);
        history.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts.Format("history.table.calculatedColumn", calculated.Name),
            redo: () => Checkpoints.Restore(owner, workbook, after),
            undo: () => Checkpoints.Restore(owner, workbook, before)));
    }

    private int FormatAt(SheetCell target) =>
        workbook.Styles.Get(workbook.Sheets[target.SheetIndex].StyleIdAt(target.Address)).NumberFormatId;

    private void NoteEntry(SheetCell target, Cell written, int previousFormat)
    {
        if (Recorder is not { IsRecording: true } recorder) return;
        var reference = target.Address.ToA1();
        var call = written.HasFormula
            ? new PulseOffice.Shell.ScriptCallStep("sheet", "SetFormula", [reference, written.Formula!])
            : written.Value.Kind switch
            {
                ValueKind.Number => new PulseOffice.Shell.ScriptCallStep("sheet", "Write", [reference, written.Value.AsNumber()]),
                ValueKind.Boolean => new PulseOffice.Shell.ScriptCallStep("sheet", "Write", [reference, written.Value.AsBoolean()]),
                ValueKind.Empty => new PulseOffice.Shell.ScriptCallStep("sheet", "Clear", [reference]),
                _ => new PulseOffice.Shell.ScriptCallStep("sheet", "Write", [reference, written.Value.AsText()]),
            };
        recorder.NoteCall(workbook, call);
        if (FormatAt(target) is var format && format != previousFormat)
            recorder.NoteCall(workbook, new PulseOffice.Shell.ScriptCallStep("sheet", "NumberFormat", [reference, (double)format]));
    }

    private Engine.Operations.ValidationOutcome Check(SheetCell target, Cell content)
    {
        if (validator is null) return Engine.Operations.ValidationOutcome.Valid;
        if (!content.HasFormula) return validator.Validate(engine, target.SheetIndex, target.Address, content.Value);

        var previous = Stored(target);
        Restore(engine, target, content);
        var value = engine.GetValue(target);
        Restore(engine, target, previous);
        return validator.Validate(engine, target.SheetIndex, target.Address, value);
    }

    private void Report(Engine.Operations.ValidationOutcome outcome)
    {
        var message = outcome.Rule?.ErrorMessage is { Length: > 0 } custom
            ? custom
            : texts["status.validation.refused"];

        status.Report(message, NotificationSeverity.Error);
    }

    public bool CanEdit()
    {
        if (workspace.Active?.IsReadOnly != true) return true;

        status.Report(texts["status.readOnly"], NotificationSeverity.Error, NotificationRemedies.EditMode);
        grid.Refresh();
        return false;
    }

    public bool IsLocked(Worksheet sheet, CellAddress address) =>
        sheet.IsLockedUnderProtection(address, workbook.Styles);

    public bool WriteValidated(SheetCell target, Cell content)
    {
        var sheet = workbook.Sheets[target.SheetIndex];
        var previous = Stored(target);

        if (!content.HasFormula && Refused(target, content.Value)) return false;

        Restore(engine, target, content);

        if (content.HasFormula && Refused(target, engine.GetValue(target)))
        {
            Restore(engine, target, previous);
            return false;
        }

        RecordWrite(target, previous, sheet[target.Address]);
        if (content.Formula?.Contains("'[", StringComparison.Ordinal) == true && engine.GetValue(target) is { IsError: true, Error: CellError.Reference })
            status.Report(texts["workbookLinks.notRead"], NotificationSeverity.Warning, LedgerRemedies.WorkbookLinks);
        return true;
    }

    public bool Refused(SheetCell target, CellValue candidate)
    {
        if (validator is null) return false;

        var outcome = validator.Validate(engine, target.SheetIndex, target.Address, candidate);
        if (!outcome.Reported) return false;

        Report(outcome);
        return outcome.Blocks;
    }

    public void RecordWrite(SheetCell target, Cell previous, Cell next)
    {
        if (previous == next) return;

        var owner = engine;
        var comments = workbook.Sheets[target.SheetIndex].Comments;
        var annotated = comments.GetValueOrDefault(target.Address) is { AnnotatedText: { } span } comment
            ? (Before: comment, After: comment with { AnnotatedText = AnnotatedSpans.Follow(previous.Value.ToString(), next.Value.ToString(), span) })
            : ((CellComment Before, CellComment After)?)null;

        void Note(Func<(CellComment Before, CellComment After), CellComment> pick)
        {
            if (annotated is { } pair && comments.ContainsKey(target.Address)) comments[target.Address] = pick(pair);
        }

        Note(pair => pair.After);
        history.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts.Format("history.cell.edit", target.Address.ToA1()),
            redo: () =>
            {
                Restore(owner, target, next);
                Note(pair => pair.After);
            },
            undo: () =>
            {
                Restore(owner, target, previous);
                Note(pair => pair.Before);
            }));
    }

    public void ClearArray(SheetCell anchor)
    {
        var owner = engine;
        var cell = workbook.Sheets[anchor.SheetIndex][anchor.Address];
        if (cell is not { IsArrayAnchor: true, ArrayFormulaRange: { } area, Formula: { } formula }) return;

        owner.ClearArrayFormula(anchor);
        history.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts["history.cell.clear"],
            redo: () => owner.ClearArrayFormula(anchor),
            undo: () => owner.SetArrayFormula(anchor, area, formula)));
    }

    private static bool LooksNumeric(string text) =>
        text.Trim() is { Length: > 0 } trimmed && trimmed.All(character => char.IsAsciiDigit(character) || character is '/' or '-' or '.' or ',' or ' ');

    private Cell Entered(Cell previous, string text, Worksheet sheet, CellAddress address)
    {
        var input = Inputs.Recognize(text);
        var value = input.Value.Kind == ValueKind.Text ? CellValue.Text(Corrected(text, sheet, address)) : input.Value;
        var entered = previous with { Formula = null, Value = value };
        return EntryStyles.StyleFor(workbook, sheet, address, input.FormatCode) is { } styleId
            ? entered with { StyleId = styleId }
            : entered;
    }

    private string Corrected(string text, Worksheet sheet, CellAddress address) =>
        !LooksNumeric(text) && autoCorrect is { } corrector && autoCorrectSettings is { Enabled: true } settings
            ? corrector.Apply(text, settings.Options with
            {
                Language = TextLanguage(sheet, address),
                CapitaliseFirstLetter = settings.Options.CapitaliseFirstLetter && text.Any(char.IsWhiteSpace),
            })
            : text;

    private string? TextLanguage(Worksheet sheet, CellAddress address) =>
        spelling?.LanguageOf(workbook, sheet, address).Canonical;

    private void Restore(CalculationEngine owner, SheetCell target, Cell cell)
    {
        var sheet = owner.Workbook.Sheets[target.SheetIndex];
        if (sheet[target.Address].StyleId != cell.StyleId)
            sheet[target.Address] = sheet[target.Address] with { StyleId = cell.StyleId };
        if (cell.HasFormula) owner.SetFormula(target, cell.Formula!);
        else owner.SetValue(target, cell.Value);
    }
}
