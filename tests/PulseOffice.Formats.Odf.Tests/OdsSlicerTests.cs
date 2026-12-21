using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdsSlicerTests
{
    [Fact]
    public void Slicers_and_timelines_come_back_whole()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Date"));
        sheet.SetValue(new CellAddress(1, 0), CellValue.Text("North"));
        sheet.SetValue(new CellAddress(1, 1), CellValue.Number(45306));
        sheet.SetValue(new CellAddress(2, 0), CellValue.Text("South"));
        sheet.SetValue(new CellAddress(2, 1), CellValue.Number(45400));
        workbook.Pivots.Add(new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(2, 1)),
            DestinationSheet = sheet.Name, Destination = new CellAddress(0, 4), OutputRange = new CellRange(new CellAddress(0, 4), new CellAddress(1, 4)),
            DateRanges = [new PivotDateRange("Date", new DateOnly(2024, 1, 1), new DateOnly(2024, 3, 31))],
            Fields = [new PivotField { SourceName = "Region", SourceColumnIndex = 0, ExcludedValues = ["South"] }, new PivotField { SourceName = "Date", SourceColumnIndex = 1, Area = PivotArea.Value }],
        });
        var slicer = new SlicerObject
        {
            Id = "s1", Name = "Where", Caption = "Region", ShowCaption = false, StyleName = "SlicerStyleDark2", Columns = 3, ButtonHeight = Twip.FromCentimeters(1),
            SortDescending = true, HideItemsWithoutData = true, MultiSelect = true, NaturalSize = SlicerObject.StandardSize, ForeignSettings = "<foreign><object a=\"1\" /></foreign>",
            Target = new SlicerTarget { FieldName = "Region", PivotIds = ["p"] },
        };
        var timeline = new TimelineObject
        {
            Id = "t1", Name = "When", Caption = "Date", StyleName = TimelineObject.DefaultStyle, Level = TimelineLevel.Days, ShowLevels = false, NaturalSize = TimelineObject.StandardSize,
            Scroll = new DateOnly(2024, 2, 1), Target = new SlicerTarget { FieldName = "Date", PivotIds = ["p"] },
        };
        sheet.Objects.Add(new PlacedObject { Id = "s1", Anchor = new CellAddress(5, 1), Content = slicer, Size = SlicerObject.StandardSize });
        sheet.Objects.Add(new PlacedObject { Id = "t1", Anchor = new CellAddress(5, 6), Content = timeline, Size = TimelineObject.StandardSize, ZOrder = 1 });

        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        var objects = new OdsReader().Read(stream).Value!.Sheets[0].Objects;

        Assert.Equal(2, objects.Count);
        var read = Assert.IsType<SlicerObject>(objects.Single(placed => placed.Id == "Where").Content);
        Assert.Equal([("North", true), ("South", false)], read.Items.Select(item => (item.Key, item.Selected)));
        Assert.Equal(slicer, read with { Id = "s1", Items = [], NaturalSize = slicer.NaturalSize, ButtonHeight = slicer.ButtonHeight });
        Assert.InRange(read.ButtonHeight.Value, slicer.ButtonHeight.Value - 2, slicer.ButtonHeight.Value + 2);
        var dates = Assert.IsType<TimelineObject>(objects.Single(placed => placed.Id == "When").Content);
        Assert.Equal(timeline with { First = new DateOnly(2024, 1, 15), Last = new DateOnly(2024, 4, 18), SelectedFirst = new DateOnly(2024, 1, 1), SelectedLast = new DateOnly(2024, 3, 31) },
            dates with { Id = "t1", NaturalSize = timeline.NaturalSize });
    }
}
