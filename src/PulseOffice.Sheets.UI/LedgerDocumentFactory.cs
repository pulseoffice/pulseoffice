using PulseOffice.Sheets.Formatting;
using PulseOffice.Localization;
using PulseOffice.Foundation.Modules;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Services;

using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Drawing;

namespace PulseOffice.Sheets.UI;

public interface ILedgerDocumentFactory
{
    OpenDocument CreateEmpty();

    OpenDocument CreateFrom(Workbook workbook, string title);

    LedgerPreparation Prepare(Workbook workbook, CancellationToken ct);

    OpenDocument CreateFrom(LedgerPreparation prepared, string title);

    OpenDocument? CreateSecondView(OpenDocument document, string title);
}

public sealed record LedgerPreparation(Workbook Workbook, CalculationEngine Engine);

public sealed class LedgerDocumentFactory(
    ICalculationEngineFactory engines,
    INewDocumentNames names,
    ICellPresenter presenter,
    PulseOffice.Sheets.Engine.Operations.ConditionalFormattingEvaluator conditional,
    IActiveSheetContext sheetContext,
    IDocumentWorkspace workspace,
    IStatusBarService status,
    ITextCatalog texts,
    LedgerCommands commands,
    LedgerSheetCommands sheets,
    LedgerFilterCommands filterCommands,
    PulseOffice.Sheets.Engine.Operations.IDataValidator validator,
    IWebResourceAccess web,
    Pivot.IPivotEngine pivots,
    IContextMenuFactory contextMenus,
    IFormDesignMode design,
    IDrawingToolState tools,
    IFormEventRunner formEvents,
    ISheetEventRunner sheetEvents,
    ICommandRecorder recorder,
    ISheetSpelling spelling,
    Text.Spelling.IAutoCorrect autoCorrect,
    Text.Spelling.IAutoCorrectSettings autoCorrectSettings,
    PulseOffice.Sheets.Engine.Operations.ISheetFill fill,
    PulseOffice.Document.Forms.IOptionGroups optionGroups,
    INameBoxResolver nameBox,
    PulseOffice.Sheets.Engine.Operations.IReferenceCycler references,
    PulseOffice.UI.Controls.Services.IRibbonStateNotifier ribbonState,
    Formatting.IRowAutoHeight rowHeights,
    Engine.Localization.IFormulaLocalization formulas,
    Formatting.ICellInputRecognizer inputs,
    Engine.Operations.ICellEditText editTexts,
    PulseOffice.UI.Controls.Links.ILinkFollower links,
    IFormControlBinding formBinding,
    Engine.Operations.IAutoInput autoInput,
    IInterfaceCulture culture,
    PulseOffice.Sheets.Engine.Operations.IRangeFilterEvaluator rangeFilters,
    ICellLinkClicking cellLinks,
    PulseOffice.UI.Controls.Links.ILinkTips linkTips,
    PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys nudges,
    IValidationAlertPrompt validationAlerts,
    ILedgerFindHighlights findHighlights,
    ISheetFormatBrush formatBrush,
    ISheetCopyMarquee copyMarquee,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus? chartParts = null,
    ICellEnterMove? enterMove = null,
    PulseOffice.Document.Forms.IFormFocusOrder? focusOrder = null,
    IFormulaBarPreference? formulaBar = null,
    LedgerViewParts.IStatusAggregates? statusAggregates = null,
    ILedgerFillToPrompt? fillTo = null,
    PulseOffice.UI.Controls.Text.ITextBoxPrimarySelection? primarySelection = null,
    ISheetSelectionSet? groupedSheets = null,
    LedgerCommentCommands? comments = null,
    PulseOffice.UI.Controls.Spelling.ISpellingMenu? spellingMenu = null,
    IPivotPageChoices? pivotPages = null,
    Slicers.ILedgerSlicerInput? slicers = null,
    INameBoxDefinition? nameDefinition = null,
    Engine.Localization.IFormulaPunctuationConvention? punctuation = null) : ILedgerDocumentFactory, IDocumentViewSource
{
    public ModuleKind Module => ModuleKind.Sheets;

    private bool Editable => workspace.Active?.IsReadOnly != true;

    private Pivot.PivotLabels PivotLabelsFor() => new LedgerPivotLabels(texts).Create();

    public OpenDocument CreateEmpty() =>
        Present(Engined(Languaged(Workbook.CreateDefault(texts["sheet.defaultName"]))), names.Next(ModuleIdentity.Sheets.BrandName));

    public OpenDocument CreateFrom(Workbook workbook, string title) => CreateFrom(Prepare(workbook, CancellationToken.None), title);

    public LedgerPreparation Prepare(Workbook workbook, CancellationToken ct)
    {
        var prepared = Engined(Languaged(workbook));
        ct.ThrowIfCancellationRequested();
        if (workbook.Calculation.ManualCalculation) prepared.Engine.AdoptStoredValues(ct);
        else prepared.Engine.RecalculateAllObserving(ct);
        ct.ThrowIfCancellationRequested();
        rangeFilters.Restore(workbook, new PulseOffice.Sheets.Engine.Operations.EngineShiftedFormulas(prepared.Engine));
        return prepared;
    }

    public OpenDocument CreateFrom(LedgerPreparation prepared, string title)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        return Present(prepared, System.IO.Path.GetFileNameWithoutExtension(title));
    }

    private Workbook Languaged(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (workbook.TextLanguage is null) workbook.DefaultLanguage = culture.Culture.Name;
        return workbook;
    }

    public OpenDocument? CreateSecondView(OpenDocument document, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(title);

        if (document.Model is not Workbook workbook) return null;
        if (document.View is not LedgerView existing) return null;

        var view = CreateView(workbook, existing.Engine, document.History);

        return document.CreateWindow(view, title);
    }

    private LedgerPreparation Engined(Workbook workbook)
    {
        var engine = engines.Create(workbook);
        engine.Web = web;
        engine.Pivots = new Pivot.PivotDataLookup(workbook, pivots, PivotLabelsFor());
        return new LedgerPreparation(workbook, engine);
    }

    private OpenDocument Present(LedgerPreparation prepared, string title)
    {
        var history = new PulseOffice.Document.Commands.UndoStack(application: new WorkbookUndoApplication(prepared.Workbook));
        var view = CreateView(prepared.Workbook, prepared.Engine, history);

        return new OpenDocument(ModuleKind.Sheets, title, view, history)
        {
            Model = prepared.Workbook,
        };
    }

    private LedgerView CreateView(Workbook workbook, CalculationEngine engine, PulseOffice.Document.Commands.UndoStack history)
    {
        copyMarquee.Follow(history);
        var view = new LedgerView(
            workbook, engine, presenter, conditional, sheetContext, workspace, history, status, texts,
            validator, contextMenus, design, tools, spelling, autoCorrect, autoCorrectSettings, autoInput: autoInput, formBinding: formBinding, linkTips: linkTips, nudges: nudges, punctuation: punctuation)
        {
            FormEvents = formEvents,
            SheetEvents = sheetEvents,
            Recorder = recorder,
            Fill = fill,
            OptionGroups = optionGroups,
            NameBox = nameBox,
            NameDefinition = nameDefinition,
            References = references,
            RibbonState = ribbonState,
            FormFocus = focusOrder is null ? null : new LedgerFormFocus(focusOrder),
            SpellingMenu = spellingMenu,
            PivotPages = pivotPages,
            RowHeights = rowHeights,
            Formulas = formulas,
            Inputs = inputs,
            EditTexts = editTexts,
            Links = links,
            CellLinks = cellLinks,
            EnterMove = enterMove ?? new FixedCellEnterMove(EnterMoveDirection.Down),
            FormulaBarPreference = formulaBar,
            StatusAggregates = statusAggregates ?? new LedgerViewParts.FixedStatusAggregates(),
            ValidationAlerts = validationAlerts,
            FindHighlights = findHighlights,
            CopyMarquee = copyMarquee,
            ChartParts = chartParts,
            PrimarySelection = primarySelection,
        };

        view.ObjectEditRequested += (_, _) =>
        {
            if (Editable) commands.EditSelectedObject();
        };
        view.CommentEditRequested += (_, _) =>
        {
            if (Editable) comments?.EditSelected();
        };
        view.SheetRenameRequested += (_, _) =>
        {
            if (Editable) _ = sheets.RenameAsync();
        };
        slicers?.Attach(view, workbook, history, () => Editable);
        view.PointerSelectionEnded += (_, _) => formatBrush.SelectionEnded();
        if (groupedSheets is not null)
        {
            void Group(object? sender, EventArgs e) => view.ShowGroupedSheets(groupedSheets.Sheets);
            view.AttachedToVisualTree += (_, _) => { groupedSheets.Changed += Group; Group(null, EventArgs.Empty); };
            view.DetachedFromVisualTree += (_, _) => groupedSheets.Changed -= Group;
        }
        view.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Escape) return;
            if (formatBrush.IsArmed)
            {
                formatBrush.Disarm();
                e.Handled = true;
            }
            copyMarquee.Clear();
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        view.FillToRequested += async (_, _) =>
        {
            if (!Editable || fillTo is null) return;
            if (await fillTo.AskAsync(view.SelectionRange, CancellationToken.None).ConfigureAwait(true) is { } target) view.FillTo(target);
        };
        view.FilterMenuRequested += (_, request) =>
        {
            if (Editable) _ = filterCommands.ShowMenuAsync(request);
        };
        return view;
    }
}
