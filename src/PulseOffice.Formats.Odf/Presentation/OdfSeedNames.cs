using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfSeedNames
{
    public string Of(SlideLayout kind, PlaceholderRole role, int occurrence) => Of(string.Empty, kind, role, occurrence);

    public string Of(string masterPrefix, SlideLayout kind, PlaceholderRole role, int occurrence) =>
        occurrence <= 1 ? $"{masterPrefix}sd_{kind}_{role}" : $"{masterPrefix}sd_{kind}_{role}{occurrence}";

    public string OfLayout(string masterId, string layoutId, PlaceholderRole role, int occurrence) =>
        $"sd_L_{Safe(masterId)}_{Safe(layoutId)}_{role}{(occurrence <= 1 ? string.Empty : occurrence.ToString(System.Globalization.CultureInfo.InvariantCulture))}";

    private string Safe(string value) => new([.. value.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]);

    public string MasterPrefix(string masterName) => masterName + "-";
}
