using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public class Round411XlsxProtectionAndCommentsTests
{
    private static Workbook RoundTrip(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;
        var read = new XlsxReader().Read(stream);
        Assert.True(read.Succeeded, string.Join("; ", read.Diagnostics));
        return read.Value!;
    }

    private static IEnumerable<string> Losses(Workbook workbook) =>
        new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses.Select(loss => loss.Code);

    [Fact]
    public void Windows_protection_alone_round_trips()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Protection = new WorkbookProtection { Windows = true };

        var read = RoundTrip(workbook);

        Assert.True(read.Protection.Windows);
        Assert.False(read.Protection.Structure);
    }

    [Fact]
    public void A_lone_threaded_comment_stays_threaded()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].Comments[CellAddress.First] = new CellComment { Text = "Question", Author = "Ada", Kind = CommentKind.Thread };

        var read = RoundTrip(RoundTrip(workbook)).Sheets[0].Comments[CellAddress.First];

        Assert.Equal(CommentKind.Thread, read.Kind);
        Assert.Equal("Question", read.Text);
    }

    [Fact]
    public void A_page_setup_read_from_xlsx_is_not_a_named_page_style()
    {
        var workbook = Workbook.CreateDefault();
        var setup = workbook.PageStyles.Default.Setup with { Margins = new(Twip.FromInches(0.7), Twip.FromInches(0.75), Twip.FromInches(0.7), Twip.FromInches(0.75)) };
        workbook.Sheets[0].PageStyleName = workbook.PageStyles.Define("Own", setup).Name;
        Assert.Contains("XLSX033", Losses(workbook));

        var read = RoundTrip(workbook);

        Assert.NotEqual("Default", read.Sheets[0].PageStyleName);
        Assert.DoesNotContain("XLSX033", Losses(read));
    }

    [Fact]
    public void Hide_all_is_declared_and_kept_as_hidden_formula()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0].SetStyle(CellAddress.First, workbook.Styles.Intern(workbook.Styles.Get(0) with { HideAll = true }));

        Assert.Contains("XLSX253", Losses(workbook));
        Assert.True(RoundTrip(workbook).Styles.Get(RoundTrip(workbook).Sheets[0].StyleIdAt(CellAddress.First)).HideFormula);
    }
}
