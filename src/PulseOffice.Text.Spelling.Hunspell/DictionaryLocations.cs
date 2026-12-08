using PulseOffice.Platform;

namespace PulseOffice.Text.Spelling.Hunspell;

public interface IDictionaryLocations
{
    IReadOnlyList<string> Folders { get; }

    IReadOnlyList<string> SystemFolders { get; }

    string UserFolder { get; }

    string? BundledFolder => null;
}

public sealed class DictionaryLocations(string userFolder, ISystemDictionaryDirectories system, string? bundledFolder = null) : IDictionaryLocations
{
    public string UserFolder { get; } = userFolder;

    public IReadOnlyList<string> SystemFolders => system.Directories;

    public string? BundledFolder => bundledFolder;

    public IReadOnlyList<string> Folders => bundledFolder is null ? [UserFolder, .. SystemFolders] : [UserFolder, .. SystemFolders, bundledFolder];
}
