using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.UI.Scripting;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using PulseOffice.Tests.Shared;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioMacroSmokeTests
{
    private static MacroSmoke Smoke(FolioScene scene) =>
        new(ModuleKind.Documents, scene.Services.GetRequiredService<FolioScriptGlobals>().Globals, scene.History,
            () => Avalonia.Threading.Dispatcher.UIThread.RunJobs())
        {
            Permissions = scene.Services.GetRequiredService<IScriptExecutionPermissions>(),
        };

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public Task Doc(string language) => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        var smoke = Smoke(scene);
        smoke.Run(language, new("doc.SetParagraph(1, \"Report\"); doc.AppendParagraph(doc.Paragraph(1) + \" bis\")"));
        Assert.Equal(["Report", "Report bis"], scene.Paragraphs);
        smoke.UndoInOneStep();
        Assert.Equal([string.Empty], scene.Paragraphs);
        scene.Window.Close();
        return Task.CompletedTask;
    });

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public Task App(string language) => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        var smoke = Smoke(scene);
        var lines = new List<string>();
        using (scene.Services.GetRequiredService<IScriptOutput>().Capture(lines.Add))
            smoke.Run(language, new("app.Log(app.Name + \"/\" + app.Module)"));
        Assert.Contains(lines.Concat(smoke.Output), line => line.Contains("PulseOffice/", StringComparison.Ordinal));
        smoke.LeavesNoUndoStep();
        scene.Window.Close();
        return Task.CompletedTask;
    });

    [Theory]
    [MemberData(nameof(MacroSmoke.Languages), MemberType = typeof(MacroSmoke))]
    public Task Files(string language) => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        var smoke = Smoke(scene);
        var name = $"smoke-{language}-{Guid.NewGuid():N}.txt";
        var lines = new List<string>();
        using (scene.Services.GetRequiredService<IScriptOutput>().Capture(lines.Add))
            smoke.Run(language, new($"files.WriteText(\"{name}\", \"hi\"); app.Log(files.Exists(\"{name}\"))"));
        var path = Path.Combine(scene.Services.GetRequiredService<IMacroFileFolder>().Root, name);
        Assert.Equal("hi", File.ReadAllText(path));
        File.Delete(path);
        Assert.Contains(lines.Concat(smoke.Output), line => line.Contains("True", StringComparison.OrdinalIgnoreCase));
        smoke.LeavesNoUndoStep();
        scene.Window.Close();
        return Task.CompletedTask;
    });
}
