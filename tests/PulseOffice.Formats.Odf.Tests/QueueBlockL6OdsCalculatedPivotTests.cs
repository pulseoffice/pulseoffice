using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class QueueBlockL6OdsCalculatedPivotTests
{
    [Fact]
    public void Calculated_fields_round_trip_through_the_extension_in_their_value_order()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Amount"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(10));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(1, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4),
            Fields =
            [
                new PivotField { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Double", SourceColumnIndex = -1, Area = PivotArea.Value, AreaOrder = 0, Formula = "=Amount*2", DisplayName = "Twice" },
                new PivotField { SourceName = "Amount", SourceColumnIndex = 1, Area = PivotArea.Value, AreaOrder = 1 },
                new PivotField { SourceName = "Half", SourceColumnIndex = -1, Formula = "=Amount/2" },
            ],
        });
        Assert.DoesNotContain(new OdsSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Severity != PulseOffice.Foundation.Diagnostics.Severity.Info && loss.Code == "ODF028");

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = Assert.Single(new OdsReader().Read(stream).Value!.Pivots);

        var values = read.In(PivotArea.Value).ToList();
        Assert.Equal(("Double", "=Amount*2", "Twice"), (values[0].SourceName, values[0].Formula, values[0].DisplayName));
        Assert.Equal(("Amount", (string?)null), (values[1].SourceName, values[1].Formula));
        var half = Assert.Single(read.Fields, field => field.SourceName == "Half");
        Assert.Equal((PivotArea.Unused, "=Amount/2"), (half.Area, half.Formula));
    }
}
