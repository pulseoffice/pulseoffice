using System.Globalization;

namespace PulseOffice.Formats;

public interface IRecordedMoments
{
    DateTimeOffset? Read(string? text);

    string Write(DateTimeOffset moment);

    string WriteUnzoned(DateTimeOffset moment);

    DateTimeOffset? ReadUniversal(string? text);

    string WriteUniversal(DateTimeOffset moment);
}

public sealed class RecordedMoments(TimeZoneInfo? zone = null) : IRecordedMoments
{
    private const int FractionDigits = 7;

    private const long HundredthTicks = TimeSpan.TicksPerMillisecond * 10;

    private TimeZoneInfo Zone => zone ?? TimeZoneInfo.Local;

    public DateTimeOffset? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var readable = WithReadableFraction(text.Trim());
        if (!DateTime.TryParse(readable, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var moment)) return null;
        if (moment.Kind != DateTimeKind.Unspecified)
            return DateTimeOffset.TryParse(readable, CultureInfo.InvariantCulture, DateTimeStyles.None, out var zoned) ? zoned : null;

        var offset = Zone.GetUtcOffset(moment);
        return moment.Ticks < offset.Ticks || DateTime.MaxValue.Ticks - moment.Ticks < -offset.Ticks
            ? new DateTimeOffset(moment, TimeSpan.Zero)
            : new DateTimeOffset(moment, offset);
    }

    public string Write(DateTimeOffset moment) =>
        moment.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture);

    public string WriteUnzoned(DateTimeOffset moment)
    {
        var wall = TimeZoneInfo.ConvertTime(moment, Zone).DateTime.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
        return Read(wall) == moment ? wall : moment.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture);
    }

    public DateTimeOffset? ReadUniversal(string? text) =>
        !string.IsNullOrWhiteSpace(text)
        && DateTimeOffset.TryParse(WithReadableFraction(text.Trim()), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)
            ? moment
            : null;

    public string WriteUniversal(DateTimeOffset moment) =>
        moment.UtcDateTime.ToString(moment.Ticks % HundredthTicks == 0 ? "yyyy-MM-ddTHH:mm:ss.ff" : "yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);

    private static string WithReadableFraction(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0) return text;

        var end = dot + 1;
        while (end < text.Length && char.IsAsciiDigit(text[end])) end++;
        return end - dot - 1 > FractionDigits ? text[..(dot + 1 + FractionDigits)] + text[end..] : text;
    }
}
