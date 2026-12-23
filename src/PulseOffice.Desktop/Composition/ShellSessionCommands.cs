using PulseOffice.Shell;
using PulseOffice.UI.Commands;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellSessionCommands(IWorkSessions sessions, IOpenDocumentPaths open)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("shell.file.session.save"),
            MenuPath = "file/sessions",
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => open.Current().Count > 0,
            Execute = async (_, ct) => await sessions.SaveCurrentAsync(ct),
        },
        new CommandDefinition
        {
            Id = new CommandId("shell.file.session.open"),
            MenuPath = "file/sessions",
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => sessions.Named.Count > 0,
            Execute = (_, ct) => sessions.OpenNamedAsync(ct),
        },
        new CommandDefinition
        {
            Id = new CommandId("shell.file.session.delete"),
            Irreversible = true,
            MenuPath = "file/sessions",
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => sessions.Named.Count > 0,
            Execute = (_, ct) => sessions.DeleteNamedAsync(ct),
        },
    ];
}
