using System.Globalization;

namespace PulseOffice.Document.Embedding;

public enum RangeLinkUpdate { Manual, OnOpen, Periodic }

public sealed record RangeLinkRefresh(RangeLinkUpdate Update, int Minutes = 0)
{
    public const int ShortestMinutes = 1;
    public const int LongestMinutes = 1440;
    private const string ManualToken = "manual";
    private const string OpenToken = "open";

    public static RangeLinkRefresh Manual { get; } = new(RangeLinkUpdate.Manual);

    public static RangeLinkRefresh OnOpen { get; } = new(RangeLinkUpdate.OnOpen);

    public static RangeLinkRefresh Every(int minutes) => new(RangeLinkUpdate.Periodic, Math.Clamp(minutes, ShortestMinutes, LongestMinutes));

    public bool IsAutomatic => Update != RangeLinkUpdate.Manual;

    public string Token => Update switch
    {
        RangeLinkUpdate.OnOpen => OpenToken,
        RangeLinkUpdate.Periodic => Math.Clamp(Minutes, ShortestMinutes, LongestMinutes).ToString(CultureInfo.InvariantCulture),
        _ => ManualToken,
    };

    public static RangeLinkRefresh Parse(string? token) =>
        token == OpenToken ? OnOpen
        : int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) && minutes > 0 ? Every(minutes)
        : Manual;
}

public sealed record SheetRangeLink(string Source, string Sheet, string Range)
{
    public RangeLinkRefresh Refresh { get; init; } = RangeLinkRefresh.Manual;

    public string? Digest { get; init; }

    public bool IsComplete => Source.Length > 0 && Sheet.Length > 0 && Range.Length > 0;

    public bool SameTarget(SheetRangeLink? other) =>
        other is not null && Source == other.Source && Sheet == other.Sheet && Range == other.Range;
}
