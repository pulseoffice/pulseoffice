using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using PulseOffice.Document.Slicers;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class XlsxSlicerTests
{
    private static Workbook Book(params DataFilterObject[] slicers)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        string[] regions = ["North", "South", "East", "North"];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("Region"));
        sheet.SetValue(new CellAddress(0, 1), CellValue.Text("Date"));
        sheet.SetValue(new CellAddress(0, 2), CellValue.Text("Amount"));
        for (var row = 0; row < regions.Length; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 0), CellValue.Text(regions[row]));
            sheet.SetValue(new CellAddress(row + 1, 1), CellValue.Number(45306 + 200 * row));
            sheet.SetValue(new CellAddress(row + 1, 2), CellValue.Number(row + 1));
        }
        foreach (var (id, column) in new[] { ("p", 6), ("q", 10) })
            workbook.Pivots.Add(new PivotDefinition
            {
                Id = id, Name = id.ToUpperInvariant(), SourceSheet = sheet.Name, SourceRange = new CellRange(CellAddress.First, new CellAddress(4, 2)),
                DestinationSheet = sheet.Name, Destination = new CellAddress(0, column),
                OutputRange = new CellRange(new CellAddress(0, column), new CellAddress(4, column + 1)),
                DateRanges = [new PivotDateRange("Date", new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31))],
                Fields =
                [
                    new PivotField { SourceName = "Date", SourceColumnIndex = 1, Area = PivotArea.Row, DateGrouping = DateGrouping.Months, DatePartOnly = true },
                    new PivotField { SourceName = "Region", SourceColumnIndex = 0, ExcludedValues = ["South"] },
                    new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value },
                ],
            });
        foreach (var slicer in slicers)
            sheet.Objects.Add(new PlacedObject { Id = slicer.Id, Anchor = new CellAddress(8, 1), Content = slicer, Size = SlicerObject.StandardSize, Anchoring = ObjectAnchoring.MoveAndSize });
        return workbook;
    }

    private static SlicerObject Region(params string[] pivots) => new()
    {
        Id = "s1", Name = "Region", Caption = "Where", StyleName = "SlicerStyleDark3", Columns = 2, SortDescending = true, ItemsWithoutDataLast = false,
        Target = new SlicerTarget { FieldName = "Region", PivotIds = pivots },
        Items = [new("South", "South", false, true), new("North", "North", true, true), new("East", "East", true, false)],
    };

    private static TimelineObject Dates() => new()
    {
        Id = "t1", Name = "Date", Caption = "When", StyleName = TimelineObject.DefaultStyle, Level = TimelineLevel.Quarters, ShowScrollbar = false,
        First = new DateOnly(2024, 1, 15), Last = new DateOnly(2025, 9, 6), SelectedFirst = new DateOnly(2024, 1, 1), SelectedLast = new DateOnly(2024, 12, 31),
        Target = new SlicerTarget { FieldName = "Date", PivotIds = ["p"] },
    };

    private static MemoryStream Written(Workbook workbook)
    {
        var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        return stream;
    }

    private static string Errors(SpreadsheetDocument document) =>
        string.Join('\n', new OpenXmlValidator(FileFormatVersions.Office2019).Validate(document, TestContext.Current.CancellationToken)
            .Where(error => error.Part is not WorkbookStylesPart)
            .Select(error => $"{error.Part?.Uri} {error.Path?.XPath}: {error.Description}").Distinct());

    private static T Back<T>(Stream stream, out Workbook read) where T : DataFilterObject
    {
        read = new XlsxReader().Read(stream).Value!;
        return Assert.IsType<T>(Assert.Single(read.Sheets[0].Objects).Content);
    }

    [Fact]
    public void A_pivot_slicer_comes_back_with_its_look_items_and_connections()
    {
        using var stream = Written(Book(Region("p", "q")));
        using (var document = SpreadsheetDocument.Open(stream, false))
        {
            Assert.Single(document.WorkbookPart!.PivotTableCacheDefinitionParts);
            Assert.True(Errors(document).Length == 0, Errors(document));
        }
        stream.Position = 0;

        var slicer = Back<SlicerObject>(stream, out var read);
        Assert.Equal(("Region", "Where", "SlicerStyleDark3", 2, true, false), (slicer.Name, slicer.Caption, slicer.StyleName, slicer.Columns, slicer.SortDescending, slicer.ItemsWithoutDataLast));
        Assert.Equal(read.Pivots.Select(pivot => pivot.Id), slicer.Target.PivotIds);
        Assert.Equal(["South", "North", "East"], slicer.Items.Select(item => item.Key));
        Assert.Equal([false, true, true], slicer.Items.Select(item => item.Selected));
        Assert.DoesNotContain(read.DefinedNames, name => name.Name.StartsWith("Slicer_", StringComparison.Ordinal));
        Assert.Equal(ObjectAnchoring.MoveAndSize, read.Sheets[0].Objects[0].Anchoring);
    }

    [Fact]
    public void A_timeline_comes_back_with_its_period()
    {
        using var stream = Written(Book(Dates()));
        using (var document = SpreadsheetDocument.Open(stream, false))
            Assert.True(Errors(document).Length == 0, Errors(document));
        stream.Position = 0;

        var timeline = Back<TimelineObject>(stream, out _);
        Assert.Equal((TimelineLevel.Quarters, "When", false, true), (timeline.Level, timeline.Caption, timeline.ShowScrollbar, timeline.ShowLevels));
        Assert.Equal((new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31)), (timeline.SelectedFirst!.Value, timeline.SelectedLast!.Value));
        Assert.Equal(new DateOnly(2024, 1, 15), timeline.First);
    }

    [Fact]
    public void A_table_slicer_comes_back_on_its_table()
    {
        var workbook = Book(new SlicerObject { Id = "s", Name = "Region", Caption = "Region", StyleName = SlicerObject.DefaultStyle, Target = new SlicerTarget { FieldName = "Region", TableName = "Sales" } });
        workbook.DatabaseRanges.Define(new DatabaseRange
        {
            Name = "Sales", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(4, 2)), ShowsFilterButtons = true,
            Filters = [new ColumnFilter(0) { AllowedValues = new HashSet<string> { "North" }, IncludeBlanks = false }],
        });
        using var stream = Written(workbook);
        using (var document = SpreadsheetDocument.Open(stream, false))
            Assert.True(Errors(document).Length == 0, Errors(document));
        stream.Position = 0;

        var slicer = Back<SlicerObject>(stream, out _);
        Assert.Equal("Sales", slicer.Target.TableName);
        Assert.Equal(["North"], slicer.Items.Where(item => item.Selected).Select(item => item.Key));
    }

    [Fact]
    public void Unknown_settings_of_a_slicer_are_kept()
    {
        using var stream = new MemoryStream();
        using (var first = Written(Book(Region("p")))) first.CopyTo(stream);
        using (var document = SpreadsheetDocument.Open(stream, true))
        {
            var part = document.WorkbookPart!.WorksheetParts.Single().GetPartsOfType<SlicersPart>().Single();
            string xml;
            using (var reader = new StreamReader(part.GetStream())) xml = reader.ReadToEnd();
            using var writer = new StreamWriter(part.GetStream(FileMode.Create));
            writer.Write(xml.Replace("caption=", "lockedPosition=\"1\" caption=", StringComparison.Ordinal));
        }
        stream.Position = 0;
        using var again = Written(new XlsxReader().Read(stream).Value!);
        using var written = SpreadsheetDocument.Open(again, false);
        using var text = new StreamReader(written.WorkbookPart!.WorksheetParts.Single().GetPartsOfType<SlicersPart>().Single().GetStream());
        Assert.Contains("lockedPosition=\"1\"", text.ReadToEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_slicer_without_a_source_is_declared()
    {
        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(Book(Region())).Losses, loss => loss.Code == "XLSX252");
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(Book(Region("p"))).Losses, loss => loss.Code is "XLSX252" or "XLSX030");
    }
}
