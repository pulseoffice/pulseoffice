using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class XlsxRevisionReadTests
{
    private const string Headers =
        "<headers xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" "
        + "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" guid=\"{00000000-0000-0000-0000-000000000001}\" "
        + "lastGuid=\"{00000000-0000-0000-0000-000000000001}\" shared=\"1\" trackRevisions=\"1\">"
        + "<header guid=\"{00000000-0000-0000-0000-000000000001}\" dateTime=\"2025-03-01T10:00:00\" maxSheetId=\"2\" "
        + "userName=\"Ada\" r:id=\"{0}\"><sheetIdMap count=\"1\"><sheetId val=\"1\"/></sheetIdMap></header></headers>";

    private const string Log =
        "<revisions xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
        + "<rcc rId=\"1\" sId=\"1\"><oc r=\"B2\"><v>4</v></oc><nc r=\"B2\"><v>9</v></nc></rcc>"
        + "<rcc rId=\"2\" sId=\"1\"><nc r=\"C3\" t=\"inlineStr\"><is><t>new</t></is></nc></rcc>"
        + "<rcc rId=\"3\" sId=\"7\"><nc r=\"A1\"><v>1</v></nc></rcc></revisions>";

    [Fact]
    public void Shared_workbook_revisions_become_tracked_changes()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(9));
        using var buffer = new MemoryStream();
        new XlsxWriter().Write(workbook, buffer);
        using (var package = SpreadsheetDocument.Open(buffer, true))
        {
            var headers = package.WorkbookPart!.AddNewPart<WorkbookRevisionHeaderPart>();
            var log = headers.AddNewPart<WorkbookRevisionLogPart>();
            Feed(headers, Headers.Replace("{0}", headers.GetIdOfPart(log), StringComparison.Ordinal));
            Feed(log, Log);
        }
        buffer.Position = 0;

        var read = new XlsxReader().Read(buffer).Value!;

        var changes = read.Changes.Changes;
        Assert.True(read.Changes.IsRecording);
        Assert.Equal(2, changes.Count);
        Assert.Equal(new CellAddress(1, 1), changes[0].Address);
        Assert.Equal(4, changes[0].Before.AsNumber());
        Assert.Equal(9, changes[0].After.AsNumber());
        Assert.Equal("Ada", changes[0].Author);
        Assert.Equal(2025, changes[0].At.Year);
        Assert.Equal(ValueKind.Empty, changes[1].Before.Kind);
        Assert.Equal("new", changes[1].After.AsText());
    }

    private static void Feed(OpenXmlPart part, string xml)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        part.FeedData(stream);
    }
}
