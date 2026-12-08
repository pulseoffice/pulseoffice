using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.History;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellHistoryCommands(ISidePanelHost panel)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("shell.view.history"),
            MenuPath = "view",
            Surface = CommandSurface.Menu | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            Execute = (_, _) =>
            {
                panel.Show(HistoryPanel.PageKey);
                return Task.CompletedTask;
            },
        },
    ];
}
