namespace PulseOffice.Printing;

public sealed record PrintedDocumentName(string Name, string Folder = "")
{
    public static implicit operator PrintedDocumentName(string name) => new(name ?? string.Empty);

    public static PrintedDocumentName Of(string name, string? path) =>
        string.IsNullOrEmpty(path) || Path.GetDirectoryName(path) is not { Length: > 0 } folder
            ? new PrintedDocumentName(name)
            : new PrintedDocumentName(name, Path.EndsInDirectorySeparator(folder) ? folder : folder + Path.DirectorySeparatorChar);
}
