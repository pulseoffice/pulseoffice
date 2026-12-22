using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerNameCommands(
    IActiveSheetContext context,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.Sheets.Engine.Operations.IDefinedNameRules rules,
    PulseOffice.UI.Controls.Panels.IListPanels panels,
    Panels.LedgerNameSource names) : LedgerCommandSet(context)
{
    public const string PageKey = "names";

    private readonly PulseOffice.Sheets.Engine.Parsing.SheetNameQuoting _quoting = new();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.name.define", "Ctrl+F3", names.DefineAsync),
        Command("ledger.name.manage", null, _ =>
        {
            panels.Show(PageKey, () => names);
            return Task.CompletedTask;
        }),
        Command("ledger.name.fromLabels", null, _ =>
        {
            FromLabels();
            return Task.CompletedTask;
        }),
    ];

    private CommandDefinition Command(string id, string? gesture, Func<CancellationToken, Task> run) =>
        Prototype(id) with
        {
            MenuPath = "sheet/names",
            DefaultGesture = gesture,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => run(ct),
        };

    private void FromLabels()
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var selection = Context.Selection;

        if (selection.RowCount < 2) return;

        var created = new List<(DefinedName Name, DefinedName? Previous)>();

        for (var column = selection.Start.Column; column <= selection.End.Column; column++)
        {
            var label = sheet[new CellAddress(selection.Start.Row, column)].Value.ToString();
            if (label.Length == 0) continue;

            var name = rules.Sanitised(label);
            if (!rules.IsValid(name)) continue;

            var range = new CellRange(
                new CellAddress(selection.Start.Row + 1, column),
                new CellAddress(selection.End.Row, column));

            var defined = new DefinedName(name, _quoting.Qualified(sheet.Name, Absolute(range)));
            created.Add((defined, workbook.FindName(name)));
        }

        if (created.Count == 0)
        {
            status.Report(texts.Format("names.created", 0), NotificationSeverity.Success);
            return;
        }

        void Redo()
        {
            foreach (var (name, _) in created) workbook.DefineName(name);
        }

        void Undo()
        {
            foreach (var (name, previous) in Enumerable.Reverse(created))
            {
                if (previous is null) workbook.RemoveName(name.Name);
                else workbook.DefineName(previous);
            }
        }

        Redo();

        Context.History?.Push(new DelegateAction(texts["command.ledger.name.fromLabels.title"], redo: Redo, undo: Undo));

        status.Report(texts.Format("names.created", created.Count(entry => entry.Previous is null)), NotificationSeverity.Success);
        Context.RequestRefresh();
    }

    private string Absolute(CellRange range) => range.IsSingleCell
        ? range.Start.ToA1(true, true)
        : $"{range.Start.ToA1(true, true)}:{range.End.ToA1(true, true)}";
}
