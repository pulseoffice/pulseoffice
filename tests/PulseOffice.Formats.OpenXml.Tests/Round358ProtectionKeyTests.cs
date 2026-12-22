using System.IO.Compression;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round358ProtectionKeyTests
{
    [Fact]
    public void A_password_typed_in_the_app_still_guards_the_sheet_and_structure_after_an_xlsx_round_trip()
    {
        var key = new PortableProtectionKeys().Create("abc");
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Sheet1");
        sheet.Protection = sheet.Protection with { IsEnabled = true, PasswordHash = key };
        workbook.Protection = workbook.Protection with { Structure = true, PasswordHash = key };

        var stream = new MemoryStream();
        Assert.True(new XlsxSpreadsheetWriter().Write(workbook, stream).Succeeded);
        stream.Position = 0;
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var reader = new StreamReader(zip.Entries.First(entry => entry.FullName.StartsWith("xl/worksheets/", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).Open());
            var xml = reader.ReadToEnd();
            Assert.Contains("algorithmName=\"SHA-512\"", xml, StringComparison.Ordinal);
            Assert.Contains("spinCount=\"100000\"", xml, StringComparison.Ordinal);
            Assert.DoesNotContain("=\"\"", xml, StringComparison.Ordinal);
        }

        stream.Position = 0;
        var reread = new XlsxReader().Read(stream).Value!;

        Assert.False(reread.Sheets[0].Protection.Accepts(string.Empty));
        Assert.True(reread.Sheets[0].Protection.Accepts("abc"));
        Assert.False(reread.Protection.Accepts(string.Empty));
        Assert.True(reread.Protection.Accepts("abc"));
    }

    [Fact]
    public void The_paired_key_gives_the_odf_digest_to_ods()
    {
        var key = new PortableProtectionKeys().Create("abc");

        Assert.Equal(WorkbookProtection.Hash("abc"), PasswordKey.ForOdf(key));
        Assert.StartsWith(PasswordKey.OoxmlPrefix, PasswordKey.ForOoxml(key), StringComparison.Ordinal);
        Assert.True(PasswordKey.Parse(key).Matches("abc"));
    }
}
