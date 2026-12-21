using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;

namespace PulseOffice.Shell;

public sealed class PackagedObjectActivation(CommandRegistry registry, Func<CommandExecutor> executor, IDocumentWorkspace workspace) : IPackagedObjectActivation
{
    public bool Open(ModuleKind module)
    {
        var id = module switch
        {
            ModuleKind.Documents => "folio.object.openPackaged",
            ModuleKind.Presentations => "deck.object.openPackaged",
            ModuleKind.Sheets => "ledger.object.openPackaged",
            _ => null,
        };
        if (id is null || registry.Find(new CommandId(id)) is not { } command || command.EnabledWhen?.Invoke(workspace.Context) != true) return false;
        _ = executor().ExecuteAsync(command, workspace.Context);
        return true;
    }
}
