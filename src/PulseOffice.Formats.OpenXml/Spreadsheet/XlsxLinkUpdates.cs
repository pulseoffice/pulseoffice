using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxLinkUpdates
{
    public WorkbookLinkUpdates Read(WorkbookProperties? properties) => properties?.UpdateLinks?.InnerText switch
    {
        "never" => WorkbookLinkUpdates.Never,
        "always" => WorkbookLinkUpdates.Always,
        _ => WorkbookLinkUpdates.Ask,
    };

    public UpdateLinksBehaviorValues? Write(WorkbookLinkUpdates updates) => updates switch
    {
        WorkbookLinkUpdates.Never => UpdateLinksBehaviorValues.Never,
        WorkbookLinkUpdates.Always => UpdateLinksBehaviorValues.Always,
        _ => null,
    };
}
