namespace PulseOffice.Platform;

public sealed class DocumentNamePatterns
{
    public IReadOnlyList<string> WithoutOwnerFiles(string extension)
    {
        ArgumentNullException.ThrowIfNull(extension);
        var bare = extension.TrimStart('*', '.');
        return bare.Length == 0 ? ["*"] : [$"[!~]*.{bare}", $"~[!$]*.{bare}"];
    }
}
