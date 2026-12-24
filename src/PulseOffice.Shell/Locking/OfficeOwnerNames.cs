namespace PulseOffice.Shell;

public enum OwnerFileLayout
{
    Word,
    Excel,
    PowerPoint,
}

public interface IOfficeOwnerNames
{
    OwnerFileLayout? LayoutOf(string documentPath);

    string? PathOf(string documentPath);

    IReadOnlyList<string> Namesakes(string documentPath);
}

public sealed class OfficeOwnerNames : IOfficeOwnerNames
{
    public const string Prefix = "~$";

    private const int LongStem = 8;
    private const int MediumStem = 7;

    private readonly Dictionary<string, OwnerFileLayout> _layouts = new(StringComparer.OrdinalIgnoreCase)
    {
        [".doc"] = OwnerFileLayout.Word,
        [".docx"] = OwnerFileLayout.Word,
        [".docm"] = OwnerFileLayout.Word,
        [".dot"] = OwnerFileLayout.Word,
        [".dotx"] = OwnerFileLayout.Word,
        [".dotm"] = OwnerFileLayout.Word,
        [".rtf"] = OwnerFileLayout.Word,
        [".odt"] = OwnerFileLayout.Word,
        [".xlsx"] = OwnerFileLayout.Excel,
        [".xlsm"] = OwnerFileLayout.Excel,
        [".xlsb"] = OwnerFileLayout.Excel,
        [".xltx"] = OwnerFileLayout.Excel,
        [".xltm"] = OwnerFileLayout.Excel,
        [".ods"] = OwnerFileLayout.Excel,
        [".ppt"] = OwnerFileLayout.PowerPoint,
        [".pptx"] = OwnerFileLayout.PowerPoint,
        [".pptm"] = OwnerFileLayout.PowerPoint,
        [".potx"] = OwnerFileLayout.PowerPoint,
        [".potm"] = OwnerFileLayout.PowerPoint,
        [".ppsx"] = OwnerFileLayout.PowerPoint,
        [".ppsm"] = OwnerFileLayout.PowerPoint,
        [".odp"] = OwnerFileLayout.PowerPoint,
    };

    public OwnerFileLayout? LayoutOf(string documentPath) =>
        _layouts.TryGetValue(Path.GetExtension(documentPath), out var layout) ? layout : null;

    public string? PathOf(string documentPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(documentPath);
        var name = Path.GetFileName(documentPath);
        if (LayoutOf(documentPath) is not { } layout || name.StartsWith(Prefix, StringComparison.Ordinal)) return null;
        var kept = layout == OwnerFileLayout.Word ? name[Dropped(Path.GetFileNameWithoutExtension(name))..] : name;
        return kept.Length == 0 || char.IsLowSurrogate(kept[0]) ? null : Path.Combine(Path.GetDirectoryName(documentPath) ?? string.Empty, Prefix + kept);
    }

    public IReadOnlyList<string> Namesakes(string documentPath)
    {
        if (LayoutOf(documentPath) != OwnerFileLayout.Word || PathOf(documentPath) is not { } owner || Path.GetDirectoryName(documentPath) is not { Length: > 0 } folder) return [];
        var ending = Path.GetFileName(owner)[Prefix.Length..];
        try
        {
            return
            [
                .. Directory.EnumerateFiles(folder)
                    .Where(other => other.EndsWith(ending, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(other, documentPath, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(PathOf(other), owner, StringComparison.OrdinalIgnoreCase)),
            ];
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static int Dropped(string stem) => stem.Length switch
    {
        >= LongStem => 2,
        MediumStem => 1,
        _ => 0,
    };
}
