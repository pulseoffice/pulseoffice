using PulseOffice.Foundation.Modules;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Presentations.UI.ObjectDialogs;

public sealed class DeckFormatPanelCommand(
    string id, string? section, CommandSurface surface, Func<SlideElement, bool> accepts, IActiveDeckContext context, IFormatPanelOpener format)
{
    public CommandDefinition ToCommand() => new()
    {
        Id = new CommandId(id),
        Module = ModuleKind.Presentations,
        Surface = surface,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => context.Target?.Selected() is { } element && accepts(element),
        Execute = (_, _) =>
        {
            if (context.Target?.Selected() is { } element && accepts(element)) format.Open(section);
            return Task.CompletedTask;
        },
    };
}
