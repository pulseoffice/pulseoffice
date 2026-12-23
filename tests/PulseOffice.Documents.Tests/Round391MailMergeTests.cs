using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round391MailMergeTests
{
    private static readonly ServiceProvider Services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();

    private static readonly MergeData People = new(["Nome", "VIP", "Importo"], [["Anna", "si", "1234.5"], ["Luca", "no", "0"], ["Carla", "si", "-7"]]);

    private static IMailMergeEngine Engine => Services.GetRequiredService<IMailMergeEngine>();

    private static TextDocument Template(params TextRun[][] paragraphs)
    {
        var document = Services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Language = "it-IT";
        document.Body.Replace([.. paragraphs.Select(runs => (Block)new ParagraphBlock(document.NextId("p"), new TextParagraph(string.Concat(runs.Select(run => run.Text))).WithRuns(runs)))]);
        return document;
    }

    private static TextRun Field(string column, FieldDetail? detail = null) =>
        new("«" + column + "»") { Field = TextFieldKind.Database, FieldArgument = column, FieldDetail = detail };

    private static IEnumerable<string> Lines(TextDocument document) => document.Body.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text);

    [Theory]
    [InlineData("#.##0,00", "1234.5", "1.234,50")]
    [InlineData("#.##0,00", "0", "0,00")]
    [InlineData("0,0", "-7", "-7,0")]
    [InlineData("#.##0,00;(#.##0,00)", "-7", "(7,00)")]
    [InlineData("xx", "1234", "34")]
    [InlineData("€ #.##0", "1234.5", "€ 1.235")]
    public void Word_number_pictures_use_the_document_separators(string picture, string value, string expected)
    {
        var letter = Engine.Record(Template([new TextRun("Importo: "), Field("Importo", new FieldDetail { Value = picture })]), new MergeData(["Importo"], [[value]]), 0);

        Assert.Equal("Importo: " + expected, Lines(letter).First());
    }

    [Fact]
    public void English_pictures_keep_point_and_comma()
    {
        Assert.Equal("1,234.50", new WordNumberPictures().Format(1234.5m, "#,##0.00", CultureInfo.GetCultureInfo("en-US")));
    }

    [Fact]
    public void Skipif_drops_the_record_and_the_merged_output_keeps_no_record_fields()
    {
        var template = Template(
            [new TextRun("x") { Field = TextFieldKind.MergeSkipIf, FieldArgument = "VIP == \"no\"" }, new TextRun("Caro "), Field("Nome")],
            [new TextRun("r") { Field = TextFieldKind.MergeRecord }, new TextRun("/"), new TextRun("s") { Field = TextFieldKind.MergeSequence }]);

        var letters = Engine.Letters(template, People, [0, 1, 2]);
        var combined = Engine.Combine(template, People, [0, 1, 2]);

        Assert.Equal([["Caro Anna", "1/1"], ["Caro Carla", "3/2"]], letters.Select(letter => Lines(letter.Document).ToArray()));
        Assert.Equal(["Caro Anna", "1/1", "Caro Carla", "3/2"], Lines(combined));
        Assert.DoesNotContain(Services.GetRequiredService<IStoryCatalog>().Paragraphs(combined).SelectMany(paragraph => paragraph.Content.Runs), run => run.Field != TextFieldKind.None);
    }

    [Fact]
    public void Next_moves_to_the_following_record_inside_one_letter()
    {
        var template = Template([new TextRun("Prossimo: "), new TextRun("n") { Field = TextFieldKind.MergeNext }, Field("Nome")]);

        Assert.Equal(["Prossimo: Luca", "Prossimo: "], Engine.Letters(template, People, [0, 1, 2]).Select(letter => Lines(letter.Document).First()));
    }

    [Fact]
    public void Nextif_moves_only_when_its_condition_holds()
    {
        var template = Template([Field("Nome"), new TextRun("?") { Field = TextFieldKind.MergeNextIf, FieldArgument = "VIP == \"si\"" }, new TextRun(" "), Field("Nome")]);

        Assert.Equal(["Luca Luca", "Carla "], Engine.Letters(template, People, [1, 2]).Select(letter => Lines(letter.Document).First()));
    }

    [Fact]
    public void Preview_follows_next_inside_the_letter()
    {
        var document = Template([Field("Nome"), new TextRun("n") { Field = TextFieldKind.MergeNext }, new TextRun(" "), Field("Nome")]);
        var records = Services.GetRequiredService<IMergeRecords>();
        records.Load(document, People);
        records.Preview(document, true);

        Services.GetRequiredService<IFieldUpdater>().Update(document, new UndoStack(), new FieldUpdate(new NoFieldLayoutFacts(), DateTime.Now));

        Assert.Equal("Anna Luca", Lines(document).First());
    }

    [Fact]
    public void A_full_page_of_merge_labels_advances_one_record_per_label()
    {
        var sheet = Services.GetRequiredService<ILabelSheets>().Sheets.Single(candidate => candidate.Name == "Avery L7163");
        var labels = Services.GetRequiredService<ILabels>().Build(new LabelRequest("«Nome»\nVia «Città»", sheet, LabelLayout.FullPage) { Merge = true, MergeColumns = ["Nome"] });
        var table = labels.Body.Blocks.OfType<TableBlock>().Single();

        Assert.Equal(14, table.Rows.Sum(row => row.Cells.Count(cell => cell.Content.Blocks.OfType<ParagraphBlock>().First().Text.Length > 0)));
        Assert.Equal(Foundation.Units.Twip.FromMillimeters(38.1), table.Rows[0].Height);
        Assert.Equal("Via «Città»", table.Cell(0, 0).Content.Blocks.OfType<ParagraphBlock>().Last().Text);

        var merged = Engine.Letters(labels, People, [0, 1, 2]);
        var cells = merged[0].Document.Body.Blocks.OfType<TableBlock>().Single().Rows[0].Cells;
        Assert.Single(merged);
        Assert.Equal(["Anna", "Luca"], cells.Where((_, index) => index % 2 == 0).Select(cell => cell.Content.Blocks.OfType<ParagraphBlock>().First().Text));
    }

    [Fact]
    public void A_single_label_fills_only_its_place()
    {
        var sheet = Services.GetRequiredService<ILabelSheets>().Sheets[0];
        var labels = Services.GetRequiredService<ILabels>().Build(new LabelRequest("Mario", sheet, LabelLayout.Single) { Row = 1, Column = 2 });
        var filled = labels.Body.Blocks.OfType<TableBlock>().Single().Rows
            .SelectMany((row, r) => row.Cells.Select((cell, c) => (r, c, cell.Content.Blocks.OfType<ParagraphBlock>().First().Text)))
            .Where(entry => entry.Text.Length > 0).ToList();

        var rowStride = sheet.VerticalPitch - sheet.Height > 0.01 ? 2 : 1;
        var columnStride = sheet.HorizontalPitch - sheet.Width > 0.01 ? 2 : 1;
        Assert.Equal([(rowStride, 2 * columnStride, "Mario")], filled);
        Assert.All(Services.GetRequiredService<ILabelSheets>().Sheets, candidate => Assert.True(candidate.Fits, candidate.Name));
    }

    [Fact]
    public void Envelope_addressee_takes_merge_fields()
    {
        var document = Template([new TextRun("Lettera")]);
        var envelopes = Services.GetRequiredService<IEnvelopes>();
        envelopes.Insert(document, new UndoStack(), new EnvelopeRequest("Spett. «Nome»", string.Empty, envelopes.Formats[0]) { MergeColumns = ["Nome"] });

        var letter = Engine.Record(document, People, 1);

        Assert.Contains("Spett. Luca", Lines(letter));
    }

    [Fact]
    public void Docproperty_company_reads_the_document_company()
    {
        var document = Template([new TextRun("c") { Field = TextFieldKind.CustomProperty, FieldArgument = "Company" }]);
        document.Properties.Company = "ACME Spa";

        Services.GetRequiredService<IFieldUpdater>().Update(document, new UndoStack(), new FieldUpdate(new NoFieldLayoutFacts(), DateTime.Now));

        Assert.Equal("ACME Spa", Lines(document).First());
    }
}
