using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.Scripting.JavaScript;
using PulseOffice.Testing;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class MacroEditorUnsavedCodeTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class Answers(params UnsavedMacroDecision[] answers) : IUnsavedMacroPrompt
    {
        private readonly Queue<UnsavedMacroDecision> _answers = new(answers);

        public List<string> Asked { get; } = [];

        public Task<UnsavedMacroDecision> AskAsync(string macro)
        {
            Asked.Add(macro);
            return Task.FromResult(_answers.Dequeue());
        }
    }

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

    private sealed class LabelsByKey : Dictionary<string, string>
    {
        public LabelsByKey()
        {
            foreach (var key in new[]
            {
                "default", "run", "stop", "check", "guide", "close", "name", "save", "output", "search", "macros", "newMacro", "duplicate", "delete",
                "empty", "runtime", "runtimeUnsandboxed", "noTopic", "unnamed", "saved", "deleted", "deleteConfirm", "deleteQuestion", "untitled",
                "guide.title", "guide.editor", "guide.docs", "guide.language", "guide.lists", "example", "parameters", "diagnostic", "diagnostic.note",
            }) this[key] = key;
        }
    }

    private static (DialogHost Host, MacroEditorView View, MacroLibrary Library, Task Shown) Open(IUnsavedMacroPrompt prompt, bool escapeCancels = false)
    {
        var library = new MacroLibrary();
        library.Store(new DocumentMacro("First", MacroLanguage.JavaScript, "1"));
        library.Store(new DocumentMacro("Second", MacroLanguage.JavaScript, "2"));
        var view = new MacroEditorView([new JavaScriptEngine()], (_, _) => throw new NotSupportedException(), new ScriptApiCatalog(),
            new NoDocumentation(), new NoOutput(), new LabelsByKey(), library, unsaved: prompt);
        var host = new DialogHost();
        var window = new Window { Width = 1300, Height = 760, Content = host };
        window.Show();
        var shown = host.ShowAsync(view, new DialogOptions { TitleKey = "x", CanCancelWithEscape = escapeCancels });
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return (host, view, library, shown);
    }

    private static void Click(Avalonia.Visual root, string label)
    {
        root.GetVisualDescendants().OfType<Button>().First(button => Equals(button.Content, label) && button.IsVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task New_close_and_switching_ask_before_dropping_the_code() => Session.Dispatch(() =>
    {
        var prompt = new Answers(UnsavedMacroDecision.Cancel, UnsavedMacroDecision.Cancel, UnsavedMacroDecision.Cancel, UnsavedMacroDecision.Save, UnsavedMacroDecision.Discard);
        var (host, view, library, _) = Open(prompt);
        var list = view.GetVisualDescendants().OfType<ListBox>().First(box => box.ItemCount == 2);
        Assert.Equal("1", view.Source);

        view.Source = "1 + 1";
        Click(view, "newMacro");
        list.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        host.Close(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["First", "First", "First"], prompt.Asked);
        Assert.Equal("1 + 1", view.Source);
        Assert.Equal(0, list.SelectedIndex);
        Assert.True(host.IsDialogOpen);
        Assert.Equal("1", library.Find("First")!.Source);

        list.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("1 + 1", library.Find("First")!.Source);
        Assert.Equal("2", view.Source);

        list.SelectedIndex = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("1 + 1", view.Source);

        view.Source = "lost on purpose";
        host.Close(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(5, prompt.Asked.Count);
        Assert.False(host.IsDialogOpen);
        Assert.Equal("1 + 1", library.Find("First")!.Source);
    }, CancellationToken.None);

    [Fact]
    public Task Saved_code_closes_at_once_and_the_delete_question_has_the_whole_row() => Session.Dispatch(() =>
    {
        var prompt = new Answers();
        var (host, view, library, _) = Open(prompt);

        Click(view, "delete");
        var confirm = view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "deleteConfirm"));
        view.UpdateLayout();
        Assert.Equal(confirm.GetVisualParent()!.Bounds.Width, confirm.Bounds.Width, 0.5);
        Assert.True(confirm.Bounds.Width > 0);
        Click(view, "deleteConfirm");
        Assert.Null(library.Find("First"));

        host.Close(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(prompt.Asked);
        Assert.False(host.IsDialogOpen);
    }, CancellationToken.None);

    [Fact]
    public Task Escape_closes_from_the_name_field_but_stays_with_the_code_editor() => Session.Dispatch(() =>
    {
        var (host, view, _, _) = Open(new Answers(), escapeCancels: true);
        static void Escape(Avalonia.Interactivity.Interactive target)
        {
            target.RaiseEvent(new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Escape, Source = target });
            Dispatcher.UIThread.RunJobs();
        }

        Escape(view.GetLogicalDescendants().OfType<AvaloniaEdit.TextEditor>().First().TextArea);
        Assert.True(host.IsDialogOpen);

        Escape(view.GetVisualDescendants().OfType<TextBox>().First(box => box.PlaceholderText == "name"));
        Assert.False(host.IsDialogOpen);
    }, CancellationToken.None);

    [Fact]
    public Task Delete_asks_for_a_second_click_before_removing_the_macro() => Session.Dispatch(() =>
    {
        var (host, view, library, _) = Open(new Answers());

        Click(view, "delete");
        Assert.NotNull(library.Find("First"));
        Assert.DoesNotContain(view.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "delete") && button.IsVisible);

        Click(view, "deleteConfirm");
        Assert.Null(library.Find("First"));
        Assert.NotNull(library.Find("Second"));
        host.Close(null);
        Dispatcher.UIThread.RunJobs();
    }, CancellationToken.None);

    [Fact]
    public Task Syntax_colours_come_from_the_theme() => Session.Dispatch(() =>
    {
        var (host, view, _, _) = Open(new Answers(UnsavedMacroDecision.Discard));
        view.Source = "// note";
        Dispatcher.UIThread.RunJobs();
        var editor = view.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
        editor.UpdateLayout();
        var textView = editor.TextArea.TextView;
        var themed = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Colors.Magenta);
        view.Resources[PulseOffice.UI.Theming.Palette.Keys.TextSecondary] = themed;

        Assert.Contains(textView.LineTransformers, transformer => transformer is ThemedHighlightingColorizer);
        Assert.Equal(themed.Color, Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(textView.GetOrConstructVisualLine(editor.Document.GetLineByNumber(1)).Elements[0].TextRunProperties.ForegroundBrush).Color);
        host.Close(null);
        Dispatcher.UIThread.RunJobs();
    }, CancellationToken.None);
}
