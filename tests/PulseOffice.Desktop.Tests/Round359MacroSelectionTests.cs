using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Scripting.JavaScript;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round359MacroSelectionTests(HeadlessDesktopSession headless)
{

    private sealed class NoOutput : IScriptOutput
    {
        public void Write(string line)
        {
        }

        public IDisposable Capture(Action<string> sink) => new MemoryStream();
    }

    private sealed class NoDocumentation : IScriptDocumentation
    {
        public IReadOnlyList<DocumentationTopic> Topics(ModuleKind module) => [];

        public IReadOnlyList<DocumentationTopic> Search(ModuleKind module, string query) => [];
    }

    private static Dictionary<string, string> Labels() => new[]
    {
        "default", "run", "stop", "check", "guide", "close", "name", "save", "output", "search", "macros", "newMacro", "duplicate", "delete",
        "empty", "runtime", "runtimeUnsandboxed", "noTopic", "unnamed", "saved", "deleted", "deleteConfirm", "deleteQuestion", "untitled",
        "guide.title", "guide.editor", "guide.docs", "guide.language", "guide.lists", "example", "parameters", "diagnostic", "diagnostic.note",
    }.ToDictionary(key => key, key => key);

    [Fact]
    public Task Selected_code_keeps_its_syntax_colours_over_a_subtle_selection() => headless.Session.Dispatch(() =>
    {
        var subtle = new SolidColorBrush(Colors.Blue, 0.2);
        var view = new MacroEditorView([new JavaScriptEngine()], (_, _) => throw new NotSupportedException(), new ScriptApiCatalog(),
            new NoDocumentation(), new NoOutput(), Labels(), new MacroLibrary());
        var window = new Window { Content = view, Resources = { [AccentService.AccentSubtleKey] = subtle } };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var area = view.GetVisualDescendants().OfType<AvaloniaEdit.Editing.TextArea>().Single();
        Assert.Null(area.SelectionForeground);
        Assert.Same(subtle, area.SelectionBrush);
        window.Close();
    }, CancellationToken.None);
}
