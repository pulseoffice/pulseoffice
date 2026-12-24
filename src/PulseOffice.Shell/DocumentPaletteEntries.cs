using PulseOffice.UI.Commands;

namespace PulseOffice.Shell;

public interface IDocumentPaletteEntries
{
    IReadOnlyList<CommandDefinition> Matching(string query, CommandContext context);
}

public sealed class NoDocumentPaletteEntries : IDocumentPaletteEntries
{
    public IReadOnlyList<CommandDefinition> Matching(string query, CommandContext context) => [];
}
