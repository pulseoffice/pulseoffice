using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round342ProtectionPermissionsTests
{
    [Theory]
    [InlineData("ods", true)]
    [InlineData("ods", false)]
    [InlineData("xlsx", true)]
    [InlineData("xlsx", false)]
    public void Excel_permissions_cross_both_formats(string format, bool allowed)
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Protection = new SheetProtection
        {
            IsEnabled = true,
            AllowFormatCells = allowed,
            AllowSort = allowed,
            AllowFormatColumns = allowed,
            AllowFormatRows = allowed,
            AllowInsertHyperlinks = allowed,
            AllowPivotTables = allowed,
            AllowEditScenarios = allowed,
        };

        var back = Through(format, workbook).Sheets[0].Protection;

        Assert.Equal(
            [allowed, allowed, allowed, allowed, allowed, allowed, allowed],
            new[] { back.AllowFormatCells, back.AllowSort, back.AllowFormatColumns, back.AllowFormatRows, back.AllowInsertHyperlinks, back.AllowPivotTables, back.AllowEditScenarios });
    }

    private Workbook Through(string format, Workbook workbook)
    {
        using var stream = new MemoryStream();
        if (format == "ods") new OdsWriter().Write(workbook, stream); else new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        return (format == "ods" ? new OdsReader().Read(stream) : new XlsxReader().Read(stream)).Value!;
    }
}
