using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PptxChromeSlots
{
    public PlaceholderSlot Date { get; } = new("dt", 10, "quarter");

    public PlaceholderSlot Footer { get; } = new("ftr", 11, "quarter");

    public PlaceholderSlot Number { get; } = new("sldNum", 12, "quarter");

    public string Name(PlaceholderSlot slot) => slot.Kind switch
    {
        "dt" => "Date Placeholder",
        "ftr" => "Footer Placeholder",
        _ => "Slide Number Placeholder",
    };
}
