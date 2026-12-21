using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using PulseOffice.Formats.Odf;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class XlsxRevisionWriteTests
{
    private static readonly DateTimeOffset Moment = new(2026, 12, 20, 9, 30, 15, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 20, 9, 30, 15)));

    private static Workbook Reviewed()
    {
        var workbook = new Workbook();
        var first = workbook.AddSheet("Data");
        var second = workbook.AddSheet("Other sheet");
        first.SetValue(new CellAddress(0, 0), CellValue.Number(3));
        first.SetValue(new CellAddress(1, 0), CellValue.Text("old"));
        first[new CellAddress(2, 0)] = new Cell { Value = CellValue.Number(6), Formula = "=SUM(A1;A1)" };
        second.SetValue(new CellAddress(4, 2), CellValue.Boolean(true));
        workbook.Changes.IsRecording = true;
        workbook.Changes.Import(
        [
            Change("a", 0, 0, CellValue.Number(1), CellValue.Number(3)) with { State = ChangeState.Accepted, Comment = "agreed\nwith <Ada>" },
            Change("b", 0, 1, CellValue.Text("old"), CellValue.Text("wrong & long")) with { State = ChangeState.Rejected },
            Change("c", 0, 2, CellValue.Number(4), CellValue.Number(6)) with { FormulaBefore = "=A1*2", FormulaAfter = "=SUM(A1;A1)", Author = "Grace" },
            new TrackedChange { Id = "d", SheetIndex = 1, Address = new CellAddress(4, 2), Before = CellValue.FromError(CellError.DivideByZero), After = CellValue.Boolean(true), Author = null, At = Moment.AddHours(3) },
            Change("e", 0, 3, CellValue.Text("gone"), CellValue.Empty) with { At = Moment.AddHours(4) },
        ]);
        return workbook;
    }

    private static TrackedChange Change(string id, int sheet, int row, CellValue before, CellValue after) =>
        new() { Id = id, SheetIndex = sheet, Address = new CellAddress(row, 0), Before = before, After = after, Author = "Ada", At = Moment };

    private static MemoryStream Written(Workbook workbook)
    {
        var buffer = new MemoryStream();
        new XlsxWriter().Write(workbook, buffer);
        buffer.Position = 0;
        return buffer;
    }

    private static Workbook Read(Stream stream)
    {
        stream.Position = 0;
        return new XlsxReader().Read(stream).Value!;
    }

    [Fact]
    public void Recorded_changes_survive_with_state_comment_author_and_date_and_agree_with_ods()
    {
        var source = Reviewed();
        using var ods = new MemoryStream();
        Assert.True(new OdsSpreadsheetWriter().Write(source, ods).Succeeded);
        ods.Position = 0;

        var fromXlsx = Read(Written(source)).Changes;
        var fromOds = new OdsSpreadsheetReader().Read(ods).Value!.Changes;

        Assert.Equal(source.Changes.Changes, fromXlsx.Changes);
        Assert.True(fromXlsx.IsRecording);
        Assert.Equal(fromOds.Changes.Select(change => (change.Id, change.SheetIndex, change.Address, change.Before, change.FormulaBefore, change.State, change.Comment, change.Author, change.At)),
            fromXlsx.Changes.Select(change => (change.Id, change.SheetIndex, change.Address, change.Before, change.FormulaBefore, change.State, change.Comment, change.Author, change.At)));
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(source).Losses, loss => loss.Code == "XLSX023");
    }

    [Fact]
    public void The_shared_workbook_parts_alone_give_the_changes_back_and_are_valid()
    {
        var source = Reviewed();
        using var package = Written(source);
        using (var document = SpreadsheetDocument.Open(package, true))
        {
            var workbook = document.WorkbookPart!;
            Assert.Equal(string.Empty, string.Join("\n", new OpenXmlValidator(FileFormatVersions.Office2016).Validate(document, TestContext.Current.CancellationToken)
                .Where(error => error.Part?.Uri.OriginalString.StartsWith("/xl/styles", StringComparison.Ordinal) != true).Select(error => error.Part?.Uri + " " + error.Path?.XPath + " " + error.Description)));
            Assert.NotNull(workbook.WorkbookUserDataPart);
            Assert.Equal(5, workbook.WorkbookRevisionHeaderPart!.WorkbookRevisionLogParts.Count());
            workbook.DeleteParts(workbook.CustomXmlParts.ToList());
        }

        var read = Read(package).Changes.Changes;

        Assert.Equal(source.Changes.Changes.Select(change => (change.SheetIndex, change.Address, change.Before, change.After, change.FormulaBefore, change.FormulaAfter, change.State, change.Author ?? "Unknown", change.At)),
            read.Select(change => (change.SheetIndex, change.Address, change.Before, change.After, change.FormulaBefore, change.FormulaAfter, change.State, change.Author!, change.At)));
    }

    [Fact]
    public void Changes_made_in_excel_after_us_win_over_our_part_and_keep_our_comments()
    {
        using var package = Written(Reviewed());
        using (var document = SpreadsheetDocument.Open(package, true))
        {
            var headers = document.WorkbookPart!.WorkbookRevisionHeaderPart!;
            string xml;
            using (var reader = new StreamReader(headers.GetStream())) xml = reader.ReadToEnd();
            xml = System.Text.RegularExpressions.Regex.Replace(xml, "lastGuid=\"[^\"]+\"", "lastGuid=\"{00000000-0000-0000-0000-000000000009}\"")
                .Replace("trackRevisions=\"1\"", "trackRevisions=\"0\"", StringComparison.Ordinal);
            Feed(headers, xml);
        }

        var read = Read(package).Changes;

        Assert.False(read.IsRecording);
        Assert.Equal("agreed\nwith <Ada>", read.Changes[0].Comment);
        Assert.Equal("a", read.Changes[0].Id);
    }

    [Fact]
    public void A_workbook_with_tables_is_not_shared_and_keeps_the_changes_in_our_part()
    {
        var source = Reviewed();
        source.Sheets[1].SetValue(new CellAddress(10, 0), CellValue.Text("Name"));
        source.Sheets[1].SetValue(new CellAddress(11, 0), CellValue.Text("x"));
        source.DatabaseRanges.Define(new DatabaseRange { Name = "People", SheetIndex = 1, Range = new CellRange(new CellAddress(10, 0), new CellAddress(11, 0)), HasHeader = true });

        using var package = Written(source);
        using (var document = SpreadsheetDocument.Open(package, false)) Assert.Null(document.WorkbookPart!.WorkbookRevisionHeaderPart);

        Assert.Equal(source.Changes.Changes, Read(package).Changes.Changes);
        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(source).Losses, loss => loss.Code == "XLSX023");
    }

    [Fact]
    public void Earlier_changes_of_a_foreign_log_follow_later_insertions_deletions_and_moves()
    {
        var source = Reviewed();
        source.Changes.Clear();
        using var package = Written(source);
        using (var document = SpreadsheetDocument.Open(package, true))
        {
            document.WorkbookPart!.DeleteParts(document.WorkbookPart.CustomXmlParts.ToList());
            Feed(document.WorkbookPart!.WorkbookRevisionHeaderPart!.WorkbookRevisionLogParts.Single(),
                "<revisions xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">"
                + "<rcc rId=\"1\" sId=\"1\"><nc r=\"B2\"><v>1</v></nc></rcc><rcc rId=\"2\" sId=\"1\"><nc r=\"B4\"><v>2</v></nc></rcc><rcc rId=\"3\" sId=\"1\"><nc r=\"D9\"><v>3</v></nc></rcc>"
                + "<rrc rId=\"4\" sId=\"1\" ref=\"A3:XFD4\" action=\"insertRow\"/><rrc rId=\"5\" sId=\"1\" ref=\"A1:A1048576\" action=\"deleteCol\"/>"
                + "<rm rId=\"6\" sheetId=\"2\" source=\"C11\" destination=\"F1\" sourceSheetId=\"1\"/></revisions>");
        }

        var changes = Read(package).Changes.Changes;

        Assert.Equal([(0, "A2"), (0, "A6"), (1, "F1")], changes.Select(change => (change.SheetIndex, change.Address.ToString())));
    }

    private static void Feed(OpenXmlPart part, string xml)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        part.FeedData(stream);
    }
}
