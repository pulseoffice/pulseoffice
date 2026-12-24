using System.IO.Compression;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round415OdsFormatTests
{
    private static (Workbook Read, string Content) Saved(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        using var archive = new ZipArchive(new MemoryStream(stream.ToArray()));
        using var reader = new StreamReader(archive.GetEntry("content.xml")!.Open());
        return (new OdsReader().Read(new MemoryStream(stream.ToArray())).Value!, reader.ReadToEnd());
    }

    [Theory]
    [InlineData("#,##0.00 \"€\"", "€")]
    [InlineData("#,##0.00 \"€\";-#,##0.00 \"€\";\"- €\"", "€")]
    [InlineData("\"R$\"#,##0.00", "R$")]
    [InlineData("#,##0 \"CHF\"", "CHF")]
    public void A_quoted_currency_symbol_is_written_as_currency(string code, string symbol)
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet[CellAddress.First] = new Cell { Value = CellValue.Number(1200) };
        sheet.SetStyle(CellAddress.First, workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register(code) }));

        var (read, content) = Saved(workbook);

        Assert.Contains("office:value-type=\"currency\"", content, StringComparison.Ordinal);
        Assert.Contains($"<number:currency-symbol>{symbol}</number:currency-symbol>", content, StringComparison.Ordinal);
        var codes = new CurrencyFormatCodes();
        var back = read.NumberFormats.CodeOf(read.Styles.Get(read.Sheets[0].StyleIdAt(CellAddress.First)).NumberFormatId);
        Assert.Equal(code, codes.Quoted(back));
    }

    [Fact]
    public void Words_after_a_number_are_not_currency()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet[CellAddress.First] = new Cell { Value = CellValue.Number(3) };
        sheet.SetStyle(CellAddress.First, workbook.Styles.Intern(workbook.Styles.Get(0) with { NumberFormatId = workbook.NumberFormats.Register("0 \"pcs\"") }));

        Assert.DoesNotContain("currency", Saved(workbook).Content, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unreadable_formula_and_the_link_choice_come_back()
    {
        var workbook = Workbook.CreateDefault();
        workbook.ExternalBooks.Updates = WorkbookLinkUpdates.Never;
        workbook.Sheets[0][CellAddress.First] = new Cell { Formula = "=1+*2", Value = CellValue.FromError(CellError.Name) };

        var read = Saved(workbook).Read;

        Assert.Equal("=1+*2", read.Sheets[0][CellAddress.First].Formula);
        Assert.Equal(WorkbookLinkUpdates.Never, read.ExternalBooks.Updates);
    }

    [Fact]
    public void A_scatter_beside_columns_keeps_its_positions_and_draws_as_a_line_elsewhere()
    {
        var workbook = Workbook.CreateDefault();
        var name = workbook.Sheets[0].Name;
        workbook.Sheets[0].Objects.Add(new PlacedObject
        {
            Id = "c", Anchor = new CellAddress(5, 0),
            Content = new PulseOffice.Charts.ChartDefinition
            {
                Id = "c", Type = PulseOffice.Charts.ChartType.ColumnLine, SourceSheet = name, SourceRange = "A1:C4",
                SeriesTypes = [PulseOffice.Charts.ChartType.Column, PulseOffice.Charts.ChartType.Scatter],
                SeriesSources = [new($"{name}!B1", $"{name}!B2:B4", $"{name}!A2:A4"), new($"{name}!C1", $"{name}!C2:C4", $"{name}!D2:D4")],
            },
        });

        var chart = (PulseOffice.Charts.ChartDefinition)Saved(workbook).Read.Sheets[0].Objects.Single().Content;

        Assert.Equal([PulseOffice.Charts.ChartType.Column, PulseOffice.Charts.ChartType.Scatter], chart.SeriesTypes);
        Assert.Equal($"{name}!D2:D4", chart.SeriesSources![1].Categories);
        Assert.Equal($"{name}!A2:A4", chart.SeriesSources[0].Categories);
    }
}
