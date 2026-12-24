using PulseOffice.Scripting.Editor;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;

namespace PulseOffice.Desktop.Composition;

public sealed class MacroDocumentPaletteEntries(IMacroPaletteEntries macros) : IDocumentPaletteEntries
{
    public IReadOnlyList<CommandDefinition> Matching(string query, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return macros.Matching(query, context.Module);
    }
}
