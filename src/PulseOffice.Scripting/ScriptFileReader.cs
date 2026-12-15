namespace PulseOffice.Scripting;

public sealed record ScriptFile(string Path, string Name, byte[] Data);

public interface IScriptFileReader
{
    ScriptFile Read(string path, IReadOnlySet<string> extensions, long maximumBytes);
}

public sealed class ScriptFileReader(IScriptExecutionPermissions permissions) : IScriptFileReader
{
    public ScriptFile Read(string path, IReadOnlySet<string> extensions, long maximumBytes)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        permissions.Demand(ScriptCapability.FileSystemRead);
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("The file path is empty.", nameof(path));
        if (!System.IO.Path.IsPathFullyQualified(path))
            throw new ArgumentException($"'{path}' is not an absolute path: give the full path of the file.", nameof(path));

        var full = System.IO.Path.GetFullPath(path);
        var extension = System.IO.Path.GetExtension(full);
        if (!extensions.Contains(extension))
            throw new ArgumentException($"'{extension}' files cannot be used here: use one of {string.Join(", ", extensions.Order(StringComparer.Ordinal))}.", nameof(path));

        var info = new FileInfo(full);
        if (!info.Exists) throw new ArgumentException($"There is no file '{full}'.", nameof(path));
        if (info.LinkTarget is not null) throw new MacroFilePathException(new ScriptMessage($"'{full}' is a link: give the path of the file itself.", ScriptRefusals.LinkKey, full));
        if (info.Length > maximumBytes)
            throw new InvalidOperationException($"'{full}' is larger than {maximumBytes / (1024 * 1024)} MB.");

        try
        {
            return new ScriptFile(full, info.Name, File.ReadAllBytes(full));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"'{full}' could not be read: {failure.Message}", failure);
        }
    }
}
