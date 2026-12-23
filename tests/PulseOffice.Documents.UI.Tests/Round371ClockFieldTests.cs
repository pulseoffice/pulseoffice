using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round371ClockFieldTests
{
    [Fact]
    public Task Opening_refreshes_date_fields_that_are_not_fixed() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var document = new TextDocument();
        document.Body.Replace([
            new ParagraphBlock("p1", new TextParagraph(string.Empty).WithRuns([new TextRun("1 gennaio 2027") { Field = TextFieldKind.Date }])),
            new ParagraphBlock("p2", new TextParagraph(string.Empty).WithRuns([new TextRun("1 gennaio 2027") { Field = TextFieldKind.Date, FieldDetail = new FieldDetail { Fixed = true } }])),
        ]);

        scene.Services.GetRequiredService<IFolioFieldRefresh>().RefreshClocks(document);

        var paragraphs = document.Body.Blocks.OfType<ParagraphBlock>().ToList();
        Assert.NotEqual("1 gennaio 2027", paragraphs[0].Text);
        Assert.Equal("1 gennaio 2027", paragraphs[1].Text);
    }, CancellationToken.None);
}
