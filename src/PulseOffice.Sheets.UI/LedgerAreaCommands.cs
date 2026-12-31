using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public enum LedgerAreaUse { Own, Each, Single }

public interface ILedgerAreaUses
{
    LedgerAreaUse Of(string commandId);

    IReadOnlyDictionary<string, LedgerAreaUse> Declared { get; }
}

public sealed class LedgerAreaUses : ILedgerAreaUses
{
    private static readonly string[] EachArea =
    [
        "ledger.fill.down", "ledger.fill.right", "ledger.fill.up", "ledger.fill.left",
        "ledger.layout.hideRows", "ledger.layout.showRows", "ledger.layout.hideColumns", "ledger.layout.showColumns",
        "ledger.format.optimalRowHeight", "ledger.calc.formulaToValue", "ledger.sparkline.delete",
    ];

    private static readonly string[] SingleArea =
    [
        "ledger.fill.series", "ledger.data.flashFill", "ledger.data.textToColumns", "ledger.data.removeDuplicates",
        "ledger.data.sort", "ledger.data.sortAscending", "ledger.data.sortDescending",
        "ledger.data.autoFilter", "ledger.data.standardFilter", "ledger.data.advancedFilter", "ledger.data.subtotals",
        "ledger.data.multipleOperations", "ledger.data.form", "ledger.data.pivotCreate", "ledger.data.streams",
        "ledger.database.define", "ledger.insert.table", "ledger.format.tableStyles", "ledger.name.fromLabels",
        "ledger.outline.group", "ledger.outline.groupRows", "ledger.outline.groupColumns",
        "ledger.outline.ungroup", "ledger.outline.ungroupRows", "ledger.outline.auto",
        "ledger.print.repeatRows", "ledger.print.repeatColumns",
        "ledger.sheet.insertRows", "ledger.sheet.insertColumns", "ledger.sheet.fillSheets", "ledger.sheet.labels",
        "ledger.sparkline.group", "ledger.sparkline.ungroup", "ledger.sparkline.insert",
        "ledger.data.random", "ledger.data.shuffle", "ledger.data.statistics",
    ];

    public IReadOnlyDictionary<string, LedgerAreaUse> Declared { get; } =
        EachArea.Select(id => KeyValuePair.Create(id, LedgerAreaUse.Each))
            .Concat(SingleArea.Select(id => KeyValuePair.Create(id, LedgerAreaUse.Single)))
            .ToDictionary(StringComparer.Ordinal);

    public LedgerAreaUse Of(string commandId) => Declared.GetValueOrDefault(commandId, LedgerAreaUse.Own);
}

public interface ILedgerAreaCommands
{
    IEnumerable<CommandDefinition> Prepared(IEnumerable<CommandDefinition> commands);
}

public sealed class LedgerAreaCommands(
    IActiveSheetContext context,
    ILedgerAreaUses uses,
    IRangeAreas geometry,
    IStatusBarService status,
    INotificationHistory notifications,
    ITextCatalog texts,
    PulseOffice.Document.Commands.IHistoryReversals reversals) : ILedgerAreaCommands
{
    public IEnumerable<CommandDefinition> Prepared(IEnumerable<CommandDefinition> commands) => commands.Select(Prepared);

    private CommandDefinition Prepared(CommandDefinition command) => uses.Of(command.Id.Value) switch
    {
        LedgerAreaUse.Each => command with { Execute = (call, ct) => context.Areas.Count > 1 ? EachAsync(command, call, ct) : command.Execute(call, ct) },
        LedgerAreaUse.Single => command with { Execute = (call, ct) => context.Areas.Count > 1 ? Refuse() : command.Execute(call, ct) },
        _ => command,
    };

    private Task Refuse()
    {
        status.Report(texts["status.areas.refused"], NotificationSeverity.Warning);
        return Task.CompletedTask;
    }

    private async Task EachAsync(CommandDefinition command, CommandContext call, CancellationToken ct)
    {
        if (context.History is not { } history) return;

        var refused = false;
        void Listen(object? sender, EventArgs e) =>
            refused |= notifications.Entries is [{ Notification: { Succeeded: false, Severity: NotificationSeverity.Warning or NotificationSeverity.Error } }, ..];

        var mark = history.Mark();
        notifications.Changed += Listen;
        try
        {
            using (history.BeginTransaction(texts[command.TitleKey]))
                foreach (var area in geometry.Disjoint(context.Areas))
                {
                    using (context.WithinArea(area)) await command.Execute(call, ct).ConfigureAwait(true);
                    if (refused) break;
                }
        }
        finally
        {
            notifications.Changed -= Listen;
        }

        if (!refused || ReferenceEquals(history.StatePoint, mark.StatePoint)) return;
        reversals.For(command.Id.Value).Revert(history, mark);
        context.RequestRefresh();
    }
}
