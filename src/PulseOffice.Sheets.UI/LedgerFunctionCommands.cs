using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerFunctionCommands(
    IActiveSheetContext context,
    IFunctionRegistry functions,
    IDialogService dialogs,
    ITextCatalog texts,
    IFormulaLocalization localization,
    IFunctionCategoryLooks looks,
    PulseOffice.UI.Icons.IIconCatalog icons,
    Engine.Operations.ISheetAutoSum autoSum,
    IStatusBarService status) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.formula.wizard") with
        {
            IconKey = "ledger.formula.wizard",
            MenuPath = "insert/formula",
            DefaultGesture = "Ctrl+F2",
            SecondaryGestures = ["Shift+F3"],
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => InsertAsync(ct),
        },

        Prototype("ledger.formula.autoSum") with
        {
            IconKey = "ledger.formula.autoSum",
            MenuPath = "insert/formula",
            DefaultGesture = "Alt+Plus",
            MacGesture = "Ctrl+Shift+T",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                AutoSum();
                return Task.CompletedTask;
            },
        },
    ];

    private void AutoSum()
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        var placements = DistinctAreas.SelectMany(area => autoSum.Plan(sheet, area)).DistinctBy(placement => placement.Target).ToList();
        if (placements.Count == 0)
        {
            if (!HasSeveralAreas && Context.Selection.IsSingleCell) EditsEmptySum();
            return;
        }
        if (EditsInPlace(placements)) return;

        var previous = placements.Select(p => (Target: new SheetCell(sheetIndex, p.Target), Cell: sheet[p.Target], p.Formula)).ToList();

        void Apply()
        {
            foreach (var entry in previous) engine.SetFormula(entry.Target, entry.Formula);
            Context.RequestRefresh();
        }

        Apply();
        Context.History?.Push(new Document.Commands.DelegateAction(
            texts["command.ledger.formula.autoSum.title"],
            redo: Apply,
            undo: () =>
            {
                foreach (var entry in previous)
                {
                    if (entry.Cell.HasFormula) engine.SetFormula(entry.Target, entry.Cell.Formula!);
                    else engine.SetValue(entry.Target, entry.Cell.Value);
                }
                Context.RequestRefresh();
            }));
    }

    private void EditsEmptySum()
    {
        var shown = localization.ToDisplay("=SUM()", texts.Language.Tag);
        Context.EditEntry(shown, Math.Max(shown.LastIndexOf(')'), 0), 0);
    }

    private bool EditsInPlace(IReadOnlyList<Engine.Operations.AutoSumPlacement> placements)
    {
        if (HasSeveralAreas || placements is not [var only] || Context.Selection.Start != Context.Selection.End || only.Target != Context.Selection.Start) return false;
        var shown = localization.ToDisplay(only.Formula, texts.Language.Tag);
        var reference = only.Source.ToString();
        var at = shown.LastIndexOf(reference, StringComparison.Ordinal);
        return Context.EditEntry(shown, Math.Max(at, 0), at < 0 ? 0 : reference.Length);
    }

    private async Task InsertAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var origin = new SheetCell(Context.SheetIndex, Context.Selection.Start);
        var wizard = new FunctionWizardView(functions, texts, localization, looks, icons)
        {
            Evaluate = typed => LiveValue(engine, typed, origin),
        };
        var typed = await dialogs.ShowAsync<string>(
            wizard,
            new DialogOptions { TitleKey = "functions.heading", PreferredWidth = 840 },
            ct).ConfigureAwait(true);

        if (typed is not { Length: > 1 }) return;
        var entry = localization.Enter(typed, texts.Language.Tag);
        if (!entry.Parses)
        {
            status.Report(texts["status.formula.invalid"], NotificationSeverity.Error);
            Context.EditEntry(typed, typed.Length, 0);
            return;
        }

        var formula = entry.Canonical;
        var address = Context.Selection.Start;
        var target = new SheetCell(Context.SheetIndex, address);
        var previous = workbook.Sheets[Context.SheetIndex][address];

        engine.SetFormula(target, formula);

        Context.History?.Push(new Document.Commands.DelegateAction(
            texts["functions.heading"],
            redo: () => engine.SetFormula(target, formula),
            undo: () =>
            {
                if (previous.HasFormula) engine.SetFormula(target, previous.Formula!);
                else engine.SetValue(target, previous.Value);
            }));

        Context.RequestRefresh();
    }

    private string? LiveValue(Engine.Recalculation.CalculationEngine engine, string typed, SheetCell origin)
    {
        try
        {
            var values = engine.EvaluateExpression(localization.ToCanonical(typed, texts.Language.Tag), origin);
            return values.Count > 0 ? values[0].ToString() : null;
        }
        catch (Exception exception) when (exception is Engine.Parsing.FormulaSyntaxException or FormatException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
