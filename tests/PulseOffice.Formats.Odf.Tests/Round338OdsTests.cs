using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round338OdsTests
{
    [Fact]
    public void The_active_sheet_survives_a_round_trip()
    {
        var workbook = new Workbook();
        workbook.AddSheet("Data");
        workbook.ActiveSheet = workbook.AddSheet("Pivot1");

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var back = new OdsReader().Read(stream).Value!;

        Assert.Equal("Pivot1", back.ActiveSheet?.Name);
    }
}
