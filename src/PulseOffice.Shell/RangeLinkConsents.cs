using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PulseOffice.Document.Embedding;

namespace PulseOffice.Shell;

public interface IRangeLinkConsents
{
    bool Holds(string documentPath, SheetRangeLink link);

    void Grant(string documentPath, IEnumerable<SheetRangeLink> links);
}

public sealed class FileRangeLinkConsents(string path, ILogger<FileRangeLinkConsents> logger) : IRangeLinkConsents
{
    private const int MaximumConsents = 2000;
    private const long LargestFile = 1024 * 1024;

    private List<string>? _held;

    public bool Holds(string documentPath, SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return Held().Contains(Fingerprint(documentPath, link));
    }

    public void Grant(string documentPath, IEnumerable<SheetRangeLink> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        var held = Held();
        var added = links.Select(link => Fingerprint(documentPath, link)).Distinct(StringComparer.Ordinal).Except(held, StringComparer.Ordinal).ToList();
        if (added.Count == 0) return;
        held.AddRange(added);
        if (held.Count > MaximumConsents) held.RemoveRange(0, held.Count - MaximumConsents);
        try
        {
            if (Path.GetDirectoryName(path) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(held));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The approved range links could not be written: they hold for this session only");
        }
    }

    private List<string> Held()
    {
        if (_held is not null) return _held;
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length <= LargestFile)
                return _held = [.. (JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)) ?? []).Where(entry => entry is { Length: 64 }).TakeLast(MaximumConsents)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.LogWarning(ex, "The approved range links could not be read: every document asks again");
        }
        return _held = [];
    }

    private string Fingerprint(string documentPath, SheetRangeLink link) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', Path.GetFullPath(documentPath), link.Source, link.Sheet, link.Range))));
}
