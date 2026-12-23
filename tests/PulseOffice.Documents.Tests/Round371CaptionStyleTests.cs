using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round371CaptionStyleTests
{
    private readonly Fixture _f = new();

    [Fact]
    public void The_paragraph_after_a_caption_is_body_text()
    {
        _f.Document.Body.Replace([new ParagraphBlock("p0", "Testo")]);
        _f.Editor.InsertTable(_f.Document, _f.History, new DocumentPosition("p0", 5), 1, 1);
        var table = _f.Document.Body.Blocks.OfType<TableBlock>().Single();
        var captions = new Captions(_f.Stories, _f.Tree, new StyleEditing(new StyleReferences(_f.Stories, _f.Tree), new FragmentRemapper(_f.Stories, _f.Tree, new PulseOffice.Documents.Objects.FrameChains())), _f.Sequences);

        captions.CaptionTable(_f.Document, _f.History, table.Id, new CaptionRequest("Tabellina", "Tabellina", "Dati", false));

        Assert.Equal(DefaultStyleNames.TextBody, _f.Document.Styles.Paragraph.Find("Tabellina")!.NextStyleName);
        Assert.Equal(DefaultStyleNames.TextBody, _f.Document.Styles.Paragraph.Find(DefaultStyleNames.Caption)!.NextStyleName);
    }
}
