using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using TextParagraph = PulseOffice.Text.Rich.TextParagraph;
using TextRun = PulseOffice.Text.Rich.TextRun;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRegionPageTests
{
    private static ParagraphBlock Text(TextDocument document, string text, bool newPage = false) =>
        new(document.NextId("p"), new TextParagraph(text) { Runs = [new TextRun(text)], PageBreakBefore = newPage });

    private static FolioScene ThreePages() => new(document =>
    {
        var style = document.Styles.Page.All.First();
        style.Header.Enabled = true;
        style.Header.Default.Replace([Text(document, "Running head")]);
        document.Body.Replace([Text(document, "one"), Text(document, "two", true), Text(document, "three", true)]);
    });

    private static Point HeaderPoint(FolioScene scene, int page)
    {
        var slot = scene.View.Canvas.Slots[page];
        var line = scene.Editor.Layout.Pages[page].Header!.Lines.First();
        return new Point(slot.X + (line.Left + 12) * scene.View.Canvas.Scale, slot.Y + (line.Top + line.Line.Height / 2) * scene.View.Canvas.Scale);
    }

    [Fact]
    public Task Double_click_on_a_later_header_keeps_the_caret_and_typing_on_that_page() => FolioScene.Session.Dispatch(() =>
    {
        var scene = ThreePages();
        var canvas = scene.View.Canvas;
        var slot = canvas.Slots[2];
        scene.Editor.PlaceCaret(new(((ParagraphBlock)scene.Document.Body.Blocks[2]).Id, 0), false);
        Dispatcher.UIThread.RunJobs();

        var at = canvas.TranslatePoint(HeaderPoint(scene, 2), scene.Window)!.Value;
        for (var click = 0; click < 2; click++)
        {
            scene.Window.MouseDown(at, MouseButton.Left);
            scene.Window.MouseUp(at, MouseButton.Left);
        }
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, scene.Editor.RegionPage);
        Assert.InRange(canvas.CaretRectangle.Y, slot.Y, slot.Y + slot.Height);
        scene.Type("Title");
        Assert.StartsWith("Title", ((ParagraphBlock)scene.Document.Styles.Page.All.First().Header.Default.Blocks[0]).Text, StringComparison.Ordinal);
        Assert.InRange(canvas.CaretRectangle.Y, slot.Y, slot.Y + slot.Height);
        scene.Press(Key.End);
        Assert.Equal(2, canvas.CaretPage()!.Value.Slot.Index);
    }, CancellationToken.None);

    [Fact]
    public Task Entering_a_later_header_never_shows_the_first_page() => FolioScene.Session.Dispatch(() =>
    {
        var scene = ThreePages();
        var pages = new List<int?>();
        scene.Editor.Changed += (_, _) => pages.Add(scene.View.Canvas.CaretPage()?.Slot.Index);

        Assert.True(scene.Services.GetRequiredService<IFolioRegionEntry>().Enter(scene.Editor, 1, true));

        Assert.All(pages, page => Assert.Equal(1, page));
        Assert.Equal(2, scene.Services.GetRequiredService<IFolioPageJump>().PageOf(scene.Editor, scene.Editor.Caret));
    }, CancellationToken.None);

    [Fact]
    public Task The_command_opens_the_header_on_the_page_of_the_caret() => FolioScene.Session.Dispatch(() =>
    {
        var scene = ThreePages();
        scene.Document.Styles.Page.All.First().Header.Enabled = false;
        scene.Editor.Reflow();
        scene.Editor.PlaceCaret(new(((ParagraphBlock)scene.Document.Body.Blocks[1]).Id, 0), false);

        var command = new Commands.FolioPageCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), scene.Services.GetRequiredService<IFolioPageStyles>(), null!,
            scene.Services.GetRequiredService<PulseOffice.Documents.Editing.IStyleEditing>(), null!, scene.Services.GetRequiredService<IFolioHeaderTarget>()).GetCommands().Single(item => item.Id == "folio.page.header");
        command.Execute(null!, CancellationToken.None);

        Assert.Equal(1, scene.View.Canvas.CaretPage()!.Value.Slot.Index);
        Assert.NotNull(scene.Editor.Layout.RegionPage(scene.Editor.Caret.ParagraphId, null));
    }, CancellationToken.None);
}
