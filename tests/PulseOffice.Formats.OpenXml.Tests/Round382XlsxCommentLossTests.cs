using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round382XlsxCommentLossTests
{
    [Fact]
    public void Only_plain_notes_report_the_lost_date()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("S");
        sheet.Comments[CellAddress.First] = new CellComment { Text = "thread", Replies = [new CommentReply { Text = "reply" }] };

        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX035");

        sheet.Comments[new CellAddress(1, 0)] = new CellComment { Text = "note" };
        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX035");
    }
}
