using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioPrintMarkupTests
{
    [Fact]
    public Task Printing_without_markup_builds_from_a_copy_and_leaves_the_screen_markup_alone() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Document.Changes.IsRecording = true;
        scene.Type("tracked");
        scene.Document.Changes.IsRecording = false;
        var open = new PulseOffice.Shell.OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "Folio1", scene.View, scene.History) { Model = scene.Document };
        var operations = scene.Services.GetServices<PulseOffice.Shell.IDocumentOperations>().Single(candidate => candidate.Module == PulseOffice.Foundation.Modules.ModuleKind.Documents);

        Assert.True(operations.SupportsPrintMarkup(open));
        Assert.True(operations.PrintMarkupByDefault(open));
        var plain = operations.BuildPrintable(open, new PrintContent(0, false, false) { Markup = false });

        Assert.NotNull(plain);
        Assert.True(plain.PageCount > 0);
        Assert.True(scene.Document.Changes.ShowChanges);
    }, CancellationToken.None);

    [Fact]
    public Task Printing_hidden_text_shows_the_hidden_runs_only_in_the_printed_copy() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("visible secret");
        var paragraph = scene.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First();
        scene.Editor.Change(() => paragraph.Content = paragraph.Content.WithRuns([.. paragraph.Content.Runs.Select(run => run with { Hidden = true })]));
        var open = new PulseOffice.Shell.OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "Folio1", scene.View, scene.History) { Model = scene.Document };
        var operations = scene.Services.GetServices<PulseOffice.Shell.IDocumentOperations>().Single(candidate => candidate.Module == PulseOffice.Foundation.Modules.ModuleKind.Documents);

        Assert.NotNull(operations.Print(open).IncludeHiddenLabel);
        Assert.Contains("secret", Printed(operations.BuildPrintable(open, new PrintContent(0, false, true))!), StringComparison.Ordinal);
        Assert.True(paragraph.Content.Runs.All(run => run.Hidden == true));
    }, CancellationToken.None);

    [Fact]
    public Task Normal_printing_leaves_out_the_hidden_runs() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("visible secret");
        var paragraph = scene.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First();
        scene.Editor.Change(() => paragraph.Content = paragraph.Content.WithRuns([.. paragraph.Content.Runs.Select(run => run with { Hidden = true })]));
        var open = new PulseOffice.Shell.OpenDocument(PulseOffice.Foundation.Modules.ModuleKind.Documents, "Folio1", scene.View, scene.History) { Model = scene.Document };
        var operations = scene.Services.GetServices<PulseOffice.Shell.IDocumentOperations>().Single(candidate => candidate.Module == PulseOffice.Foundation.Modules.ModuleKind.Documents);

        Assert.DoesNotContain("secret", Printed(operations.BuildPrintable(open)!), StringComparison.Ordinal);
        Assert.DoesNotContain("secret", Printed(operations.BuildPrintable(open, new PrintContent(0, false, false))!), StringComparison.Ordinal);
    }, CancellationToken.None);

    private static string Printed(IPrintableDocument printable)
    {
        var canvas = new RecordingCanvas(printable.PageSize(0));
        printable.PaintPage(0, canvas);
        return string.Concat(canvas.Texts);
    }

    private sealed class RecordingCanvas(PulseOffice.Foundation.Units.DocumentSize size) : IPageCanvas
    {
        public List<string> Texts { get; } = [];

        public PulseOffice.Foundation.Units.DocumentSize PageSize { get; } = size;

        public PulseOffice.Foundation.Units.Twip MeasureText(string text, PrintFont font) => PulseOffice.Foundation.Units.Twip.FromPoints(text.Length * font.SizePoints / 2);

        public void FillRectangle(PulseOffice.Foundation.Units.DocumentRect rect, PrintColor color)
        {
        }

        public void DrawLine(PulseOffice.Foundation.Units.DocumentPoint from, PulseOffice.Foundation.Units.DocumentPoint to, PrintColor color, PulseOffice.Foundation.Units.Twip thickness)
        {
        }

        public void DrawText(string text, PulseOffice.Foundation.Units.DocumentRect bounds, PrintFont font, PrintColor color, TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) =>
            Texts.Add(text);

        public void DrawPath(PrintPath path)
        {
        }

        public void DrawImage(PageImage image, PulseOffice.Foundation.Units.DocumentRect bounds)
        {
        }
    }
}
