using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using TextFieldKind = PulseOffice.Text.Rich.TextFieldKind;
using TextParagraph = PulseOffice.Text.Rich.TextParagraph;
using TextRun = PulseOffice.Text.Rich.TextRun;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round412FolioPdfLinkMarkTests
{
    [Fact]
    public Task Bookmarks_in_notes_cross_references_and_linked_objects_reach_the_pdf() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var body = new ParagraphBlock("p1", new TextParagraph("See x.") { Runs = [new TextRun("See "), new TextRun("x") { Field = TextFieldKind.Bookmark, FieldArgument = "inNote" }, new TextRun("y") { Field = TextFieldKind.Bookmark, FieldArgument = "gone" }, new TextRun(".")] })
        {
            Marks = [new NoteMark(5, "fn1"), new ObjectMark(5, "pic")],
        };
        document.Body.Add(body);
        document.Notes.Add(new Note("fn1", NoteKind.Footnote, new BlockContainer([new ParagraphBlock("np", "note") { Marks = [new BookmarkMark(0, "inNote", MarkEdge.Point)] }])));
        document.Objects.Add(new AnchoredObject("pic", new AsCharacterAnchor("p1"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(30), Twip.FromPoints(20)))
        {
            Hyperlink = "https://example.com/",
        });
        var page = scene.Services.GetRequiredService<IDocumentLayoutEngine>().Layout(document).Pages[0];
        var marks = scene.Services.GetRequiredService<IFolioPrintMarks>();
        var canvas = new LinkRecorder();

        marks.Mark(canvas, page, marks.Index(document));

        Assert.Contains("inNote", canvas.Targets);
        Assert.Contains("#inNote", canvas.Links);
        Assert.DoesNotContain("#gone", canvas.Links);
        Assert.Contains("https://example.com/", canvas.Links);
    }, CancellationToken.None);

    private sealed class LinkRecorder : IPageCanvas
    {
        public List<string> Links { get; } = [];

        public List<string> Targets { get; } = [];

        public DocumentSize PageSize { get; } = new(Twip.FromPoints(600), Twip.FromPoints(800));

        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * 6);

        public void FillRectangle(DocumentRect rect, PrintColor color)
        {
        }

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness)
        {
        }

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle)
        {
        }

        public void DrawPath(PrintPath path)
        {
        }

        public void DrawImage(PageImage image, DocumentRect bounds)
        {
        }

        public void MarkLink(DocumentRect area, string target) => Links.Add(target);

        public void MarkTarget(string name, double topPoints) => Targets.Add(name);
    }
}
