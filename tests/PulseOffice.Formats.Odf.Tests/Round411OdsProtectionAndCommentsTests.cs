using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public class Round411OdsProtectionAndCommentsTests
{
    private static byte[] Write(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        return stream.ToArray();
    }

    private static Workbook Read(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var result = new OdsReader().Read(stream);
        Assert.True(result.Succeeded);
        return result.Value!;
    }

    private static byte[] ReplaceContent(byte[] bytes, Func<string, string> change)
    {
        using var output = new MemoryStream();
        using (var source = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
        using (var target = new ZipArchive(output, ZipArchiveMode.Create, true))
        {
            foreach (var entry in source.Entries)
            {
                using var input = new StreamReader(entry.Open(), Encoding.UTF8);
                var text = input.ReadToEnd();
                var copy = target.CreateEntry(entry.FullName, entry.FullName == "mimetype" ? CompressionLevel.NoCompression : CompressionLevel.Fastest);
                using var writer = new StreamWriter(copy.Open(), new UTF8Encoding(false));
                writer.Write(entry.FullName == "content.xml" ? change(text) : text);
            }
        }
        return output.ToArray();
    }

    private static IEnumerable<string> Losses(Workbook workbook) =>
        new OdsSpreadsheetWriter().CheckFidelity(workbook).Losses.Select(loss => loss.Code);

    [Fact]
    public void Windows_protection_alone_round_trips_and_is_declared()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Protection = new WorkbookProtection { Windows = true, PasswordHash = WorkbookProtection.Hash("pw") };

        var read = Read(Write(workbook));

        Assert.True(read.Protection.Windows);
        Assert.False(read.Protection.Structure);
        Assert.True(read.Protection.Accepts("pw"));
        Assert.Contains("ODF288", Losses(workbook));
    }

    [Fact]
    public void A_legacy_excel_sheet_password_is_kept_in_ods()
    {
        var workbook = Workbook.CreateDefault();
        var hash = new LegacyExcelHash().Of("pw").ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
        workbook.Sheets[0].Protection = new SheetProtection { IsEnabled = true, PasswordHash = PasswordKey.OoxmlLegacyPrefix + hash };

        var read = Read(Write(workbook));

        Assert.Equal(PasswordKey.OoxmlLegacyPrefix + hash, read.Sheets[0].Protection.PasswordHash);
        Assert.True(read.Sheets[0].Protection.Accepts("pw"));
        Assert.False(read.Sheets[0].Protection.Accepts("other"));
        Assert.DoesNotContain("ODF029", Losses(workbook));
    }

    [Fact]
    public void Extension_permissions_and_allowed_ranges_are_declared_as_kept()
    {
        var workbook = Workbook.CreateDefault();
        Assert.True(CellRange.TryParseA1("A1:B2", out var range));
        workbook.Sheets[0].Protection = new SheetProtection
        {
            IsEnabled = true,
            AllowEditObjects = true,
            AllowedRanges = [new AllowedEditRange("Area", [range])],
        };

        var losses = new OdsSpreadsheetWriter().CheckFidelity(workbook).Losses;

        Assert.Contains(losses, loss => loss.Code == "ODF026" && loss.Message.Contains("extension", StringComparison.Ordinal));
        Assert.Contains(losses, loss => loss.Code == "ODF289");
    }

    [Fact]
    public void Hidden_and_protected_cells_keep_hide_all()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetStyle(CellAddress.First, workbook.Styles.Intern(workbook.Styles.Get(0) with { HideAll = true }));

        var bytes = Write(workbook);
        var read = Read(bytes);

        Assert.Contains("hidden-and-protected", Encoding.UTF8.GetString(bytes) + ReadStyles(bytes), StringComparison.Ordinal);
        var style = read.Styles.Get(read.Sheets[0].StyleIdAt(CellAddress.First));
        Assert.True(style.HideAll);
        Assert.True(style.Locked);
    }

    private static string ReadStyles(byte[] bytes)
    {
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        return string.Concat(new[] { "content.xml", "styles.xml" }.Select(name =>
        {
            using var reader = new StreamReader(archive.GetEntry(name)!.Open(), Encoding.UTF8);
            return reader.ReadToEnd();
        }));
    }

    [Fact]
    public void A_lone_thread_stays_a_thread()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Comments[CellAddress.First] = new CellComment { Text = "Question", Author = "Ada", Kind = CommentKind.Thread };

        var read = Read(Write(workbook)).Sheets[0].Comments[CellAddress.First];

        Assert.Equal(CommentKind.Thread, read.Kind);
        Assert.Equal("Question", read.Text);
    }

    [Fact]
    public void A_thread_with_paragraphs_in_its_texts_is_still_read()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Comments[CellAddress.First] = new CellComment { Text = "placeholder" };
        var bytes = ReplaceContent(Write(workbook), content => Regex.Replace(content,
            "<office:annotation\\b.*?</office:annotation>",
            "<office:annotation office:display=\"false\"><dc:date/><text:p>[Threaded comment] fallback</text:p>"
            + "<loext:threaded-comment loext:id=\"t1\" loext:date-time=\"2026-12-01T10:00:00\" loext:resolved=\"true\">"
            + "<loext:text><text:p>First note</text:p></loext:text>"
            + "<loext:reply loext:id=\"t2\" loext:date-time=\"2026-12-01T11:00:00\"><loext:text><text:p>Reply one</text:p></loext:text></loext:reply>"
            + "</loext:threaded-comment></office:annotation>", RegexOptions.Singleline));

        var comment = Read(bytes).Sheets[0].Comments[CellAddress.First];

        Assert.Equal("First note", comment.Text);
        Assert.True(comment.IsResolved);
        Assert.Equal(CommentKind.Thread, comment.Kind);
        Assert.Equal("Reply one", Assert.Single(comment.Replies).Text);
        Assert.Equal(2026, comment.CreatedAt?.Year);
    }
}
