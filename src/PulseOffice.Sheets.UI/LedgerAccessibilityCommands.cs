using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerAccessibilityCommands(IActiveSheetContext context, IListPanels panels, Panels.LedgerAccessibilitySource source) : LedgerCommandSet(context)
{
    public const string PageKey = "accessibility";

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.tools.accessibilityCheck") with
        {
            MenuPath = "tools/document",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, _) =>
            {
                panels.Show(PageKey, () => source);
                return Task.CompletedTask;
            },
        },
    ];
}
