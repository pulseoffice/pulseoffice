using System.Globalization;
using System.Text.Json;

namespace PulseOffice.Shell;

public sealed class LockFileFormat
{
    public const int MaximumLength = 4096;

    private const string Moment = "dd.MM.yyyy HH:mm";

    private const string ProcessPrefix = "pulseoffice-process:";

    public string Write(ShareClaim claim) =>
        $",{Escape(claim.User)},{Escape(claim.Machine)},{claim.Taken.ToString(Moment, CultureInfo.InvariantCulture)},{ProcessField(claim.Process)};";

    private string ProcessField(RecoveryOwner? process) =>
        process is null ? string.Empty
        : string.Create(CultureInfo.InvariantCulture, $"{ProcessPrefix}{process.ProcessId}:{process.Started.ToUnixTimeMilliseconds()}");

    private RecoveryOwner? ProcessOf(IReadOnlyList<string> fields)
    {
        if (fields.Count < 5 || !fields[4].StartsWith(ProcessPrefix, StringComparison.Ordinal)) return null;
        var parts = fields[4][ProcessPrefix.Length..].Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            || !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var started)
            || started < -62135596800000L || started > 253402300799999L) return null;
        return new RecoveryOwner(id, DateTimeOffset.FromUnixTimeMilliseconds(started));
    }

    public ShareClaim? Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (text.TrimStart().StartsWith('{'))
        {
            try
            {
                return JsonSerializer.Deserialize<ShareClaim>(text);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        var fields = Fields(text);
        if (fields.Count < 4) return null;

        var taken = DateTimeOffset.TryParseExact(fields[3], Moment, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal, out var parsed) ? parsed : DateTimeOffset.MinValue;
        var user = fields[1].Length > 0 ? fields[1] : fields[0];
        return new ShareClaim(user, fields[2], taken, ProcessOf(fields));
    }

    private List<string> Fields(string text)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\\' && index + 1 < text.Length)
            {
                current.Append(text[++index]);
                continue;
            }

            if (character is ',' or ';')
            {
                fields.Add(current.ToString());
                current.Clear();
                if (character == ';') break;
                continue;
            }

            current.Append(character);
        }

        return fields;
    }

    private string Escape(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal).Replace(";", "\\;", StringComparison.Ordinal);
}
