using PulseOffice.UI.Commands;

namespace PulseOffice.Shell.Surfaces;

public sealed record MenuEntry(
    string Title,
    CommandDefinition? Command,
    string? Gesture,
    bool IsEnabled,
    bool? IsChecked,
    string? Description,
    Lazy<IReadOnlyList<MenuBlock>>? Children)
{
    public IReadOnlyList<MenuBlock> Blocks => Children?.Value ?? [];

    public bool IsGroup => Command is null;
}

public sealed record MenuBlock(string? Title, IReadOnlyList<MenuEntry> Entries);
