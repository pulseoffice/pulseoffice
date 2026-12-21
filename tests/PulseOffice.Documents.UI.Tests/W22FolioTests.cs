using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class W22FolioTests
{
    private static FolioScene Scene(TextParagraph paragraph) => new(document => document.Body.Replace([new ParagraphBlock("one", paragraph)]));

    private static string? FontOf(FolioScene scene, int block) =>
        scene.Document.Body.Blocks.OfType<ParagraphBlock>().ElementAt(block).Content.Runs.FirstOrDefault()?.Font;

    [Fact]
    public Task Enter_keeps_the_direct_character_format_for_the_next_paragraphs() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Scene(new TextParagraph("alfa").WithRuns([new TextRun("alfa") { Font = "Georgia" }]));
        scene.Editor.PlaceCaret(new DocumentPosition("one", 4), false);

        scene.Editor.SplitParagraph();
        scene.Editor.SplitParagraph();
        scene.Editor.Type("beta");

        Assert.Equal(["alfa", "", "beta"], scene.Paragraphs);
        Assert.Equal("Georgia", FontOf(scene, 2));
    }, CancellationToken.None);

    [Fact]
    public Task The_next_style_of_a_heading_wins_over_its_direct_format() => FolioScene.Session.Dispatch(() =>
    {
        var scene = Scene(new TextParagraph("alfa") { StyleName = "Heading 1" }.WithRuns([new TextRun("alfa") { Font = "Georgia" }]));
        scene.Editor.PlaceCaret(new DocumentPosition("one", 4), false);

        scene.Editor.SplitParagraph();
        scene.Editor.Type("beta");

        Assert.NotEqual("Georgia", FontOf(scene, 1));
    }, CancellationToken.None);

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, true, true, true)]
    public Task The_text_grid_is_drawn_on_screen_or_on_paper_as_the_page_style_says(bool display, bool print, bool printing, bool drawn) => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var style = scene.Document.Styles.Page.Find(scene.Document.InitialPageStyle)!;
        style.TextGrid = new PageTextGrid { Color = 0xFF000000, Display = display, Print = print };
        scene.Editor.Reflow();
        var page = scene.Editor.Layout.Pages[0];
        using var bitmap = new RenderTargetBitmap(new PixelSize((int)page.Width, (int)page.Height), new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.White, new Rect(0, 0, page.Width, page.Height));
            scene.Services.GetRequiredService<IPageRenderer>().Paint(scene.Services.GetRequiredService<IPageSurfaceFactory>().Screen(context), page, null, PageMarks.None with { Printing = printing });
        }
        var pixels = scene.Services.GetRequiredService<IBitmapPixels>().Read(bitmap);
        var x = (int)(page.Content.X + page.Content.Width / 2);
        var top = (int)page.Content.Y + 7;
        var darkest = Enumerable.Range(top, 14).Min(y => pixels.Pixels[(y * pixels.Width + x) * 4]);

        Assert.Equal(drawn, darkest < 240);
    }, CancellationToken.None);

    private sealed class Opened : PulseOffice.UI.Commands.IPackagedObjectActivation
    {
        public PulseOffice.Foundation.Modules.ModuleKind? Module { get; private set; }

        public bool Open(PulseOffice.Foundation.Modules.ModuleKind module)
        {
            Module = module;
            return true;
        }
    }

    [Fact]
    public Task Activating_an_embedded_document_opens_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("x");
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();
        objects.Insert(scene.Editor, new ObjectInsertion(new PulseOffice.Document.Embedding.PackagedObject { Id = "p", FileName = "a.ods", MediaType = "application/octet-stream", Data = new byte[] { 1 } },
            PulseOffice.Document.Embedding.FormulaObject.StandardSize, ObjectAnchorKind.AsCharacter, WrapMode.None));
        scene.Editor.SelectObject(scene.Document.Objects.All.Single().Id);
        var opened = new Opened();

        Assert.True(new FolioObjectActivation(objects, packaged: opened).ActivateAsync(scene.Editor, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal(PulseOffice.Foundation.Modules.ModuleKind.Documents, opened.Module);
    }, CancellationToken.None);
}
