using System.Security.Cryptography;
using System.Text;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using Xunit;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round371DocxLegacyProtectionTests
{
    private static W.DocumentProtection LegacyElement()
    {
        var salt = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
        var current = SHA1.HashData([.. salt, .. Encoding.Unicode.GetBytes("7EEDCE64")]);
        current = SHA1.HashData([.. current, .. BitConverter.GetBytes(0)]);
        return new W.DocumentProtection
        {
            Edit = W.DocumentProtectionValues.ReadOnly,
            Enforcement = true,
            CryptographicAlgorithmSid = 4,
            CryptographicSpinCount = 1,
            Hash = Convert.ToBase64String(current),
            Salt = Convert.ToBase64String(salt),
        };
    }

    [Fact]
    public void A_legacy_word_hash_keeps_its_password_and_is_written_back_in_the_legacy_form()
    {
        var codec = new DocxProtectionCodec();
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();

        codec.Read(LegacyElement(), document);

        var key = document.Protection.Key;
        Assert.NotNull(key);
        Assert.True(new ProtectionKeys().Matches(key, "Example"));
        Assert.False(new ProtectionKeys().Matches(key, "example"));
        var written = codec.Write(document)!;
        Assert.Equal(4, written.CryptographicAlgorithmSid!.Value);
        Assert.Equal(LegacyElement().Hash!.Value, written.Hash!.Value);
        Assert.Null(written.AlgorithmName);
    }

    [Fact]
    public void Editing_exceptions_whose_ids_end_in_the_same_digits_stay_two_ranges_in_docx()
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocumentFactory(new DefaultStyleSheetFactory()).Create();
        document.Body.Replace([
            new ParagraphBlock("p1", "Uno") { Marks = [new EditableRangeMark(0, "edit1", MarkEdge.Start), new EditableRangeMark(3, "edit1", MarkEdge.End)] },
            new ParagraphBlock("p2", "Due") { Marks = [new EditableRangeMark(0, "range1", MarkEdge.Start), new EditableRangeMark(3, "range1", MarkEdge.End)] },
        ]);
        using var stream = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, stream).Succeeded);
        stream.Position = 0;

        var read = composer.Reader(DocxFlavour.Document).Read(stream).Value!;

        var ids = read.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Marks.OfType<EditableRangeMark>()).Select(mark => mark.RangeId).Distinct().ToList();
        Assert.Equal(2, ids.Count);
    }
}
