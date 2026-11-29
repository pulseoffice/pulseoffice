using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRibbonFontTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static void Run(FolioScene scene, string id, object argument)
    {
        var commands = new FolioRibbonCommands(scene.Services.GetRequiredService<IActiveFolioContext>(), null!, null!, new NoMemory(), null!, null!, null!, null!, null!).GetCommands();
        commands.Single(command => command.Id.Value == id).Execute(Context with { Argument = argument }, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static IReadOnlyList<TextRun> Runs(FolioScene scene) =>
        scene.Document.Body.Blocks.OfType<ParagraphBlock>().First().Content.Runs;

    [Fact]
    public Task Font_and_size_from_the_ribbon_apply_to_the_selection() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        scene.Type("Hello world");
        scene.Editor.SelectAll();

        Run(scene, "folio.format.fontFamily", "Arial");
        Run(scene, "folio.format.fontSize", 20d);

        Assert.All(Runs(scene), run => Assert.Equal(("Arial", 20d), (run.Font, run.FontSize)));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Font_and_size_chosen_at_a_caret_in_a_new_document_apply_to_the_text_typed_next() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();

        Run(scene, "folio.format.fontFamily", "Arial");
        Run(scene, "folio.format.fontSize", 20d);

        Assert.Equal(("Arial", 20d), (scene.Editor.EffectiveRun().Font, scene.Editor.EffectiveRun().FontSize));
        scene.Type("abc");
        Assert.Contains(Runs(scene), run => run.Text == "abc" && run.Font == "Arial" && run.FontSize == 20d);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Size_chosen_at_a_caret_after_a_space_applies_only_to_the_text_typed_next() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        scene.Type("Plain ");

        Run(scene, "folio.format.fontSize", 30d);
        scene.Type("big");

        Assert.Contains(Runs(scene), run => run.Text == "big" && run.FontSize == 30d);
        Assert.DoesNotContain(Runs(scene), run => run.Text.Contains("Plain", StringComparison.Ordinal) && run.FontSize == 30d);
        return Task.CompletedTask;
    });
}
