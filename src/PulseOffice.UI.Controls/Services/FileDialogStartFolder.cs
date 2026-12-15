namespace PulseOffice.UI.Controls.Services;

public sealed class FileDialogStartFolder(Func<string, bool> exists, Func<IReadOnlyList<string?>> fallbacks)
{
    private string? _last;

    public FileDialogStartFolder() : this(Directory.Exists, () =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    ])
    {
    }

    public string? Choose(string? preferred) =>
        new[] { preferred, _last }.Concat(fallbacks()).FirstOrDefault(folder => folder is { Length: > 0 } && exists(folder));

    public void Used(string? chosenPath)
    {
        if (chosenPath is { Length: > 0 } && Path.IsPathRooted(chosenPath) && Path.GetDirectoryName(chosenPath) is { Length: > 0 } folder) _last = folder;
    }
}
