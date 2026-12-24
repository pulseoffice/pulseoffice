using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;
using Tc = DocumentFormat.OpenXml.Office2019.Excel.ThreadedComments;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round415XlsxThreadTests
{
    private static Workbook Open(byte[] bytes) => new XlsxReader().Read(new MemoryStream(bytes)).Value!;

    private static byte[] Save(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        return stream.ToArray();
    }

    private static byte[] Sample => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Review", "threaded-comments.xlsx"));

    [Fact]
    public void Comment_ids_persons_and_accounts_survive()
    {
        static List<string> Entries(byte[] bytes)
        {
            using var document = SpreadsheetDocument.Open(new MemoryStream(bytes), false);
            var part = document.WorkbookPart!;
            return
            [
                .. part.WorkbookPersonParts.Single().PersonList!.Elements<Tc.Person>().Select(person => $"{person.Id} {person.DisplayName} {person.UserId} {person.ProviderId}"),
                .. part.WorksheetParts.Single().WorksheetThreadedCommentsParts.Single().ThreadedComments!.Elements<Tc.ThreadedComment>()
                    .Select(entry => $"{entry.Ref} {entry.Id} {entry.ParentId} {entry.PersonId} {entry.DT!.Value.ToUniversalTime().Hour} {entry.ThreadedCommentMentions?.Elements<Tc.Mention>().Single().MentionpersonId}"),
            ];
        }

        var hours = Entries(Save(Open(Sample)));

        Assert.Equal(5, hours.Count);
        Assert.Contains("{AAAAAAAA-1111-4111-8111-111111111111} Ada Root ada None", hours);
        Assert.Contains("A1 {22222222-2222-4222-8222-222222222222} {11111111-1111-4111-8111-111111111111} {BBBBBBBB-1111-4111-8111-111111111111} 11 ", hours);
        Assert.Contains("A2 {33333333-3333-4333-8333-333333333333}  {BBBBBBBB-1111-4111-8111-111111111111} 12 {AAAAAAAA-1111-4111-8111-111111111111}", hours);
    }

    [Fact]
    public void A_note_has_no_invented_date_and_loses_none()
    {
        var workbook = Open(Sample);

        Assert.Null(workbook.Sheets[0].Comments[new CellAddress(2, 0)].CreatedAt);
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX243");
    }
}
