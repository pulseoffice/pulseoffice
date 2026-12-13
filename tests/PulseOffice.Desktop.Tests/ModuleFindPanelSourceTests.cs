using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.Shell.Navigation;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ModuleFindPanelSourceTests(HeadlessDesktopSession desktop)
{
    [Fact]
    public Task The_open_panel_shows_the_options_of_the_module_in_front() => desktop.Session.Dispatch(() =>
    {
        var workspace = new DocumentWorkspace();
        var source = new ModuleFindPanelSource(workspace);
        source.Register(ModuleKind.Documents, () => new TargetFindPanelSource(() => new Target("find.matchCase", "find.previous"), _ => Task.CompletedTask));
        source.Register(ModuleKind.Sheets, () => new TargetFindPanelSource(() => new Target("find.matchCase"), _ => Task.CompletedTask));
        workspace.Open(new OpenDocument(ModuleKind.Documents, "text", new Panel(), new UndoStack()));
        var view = new FindPanelView(source, new TextCatalog(UiLanguage.English));
        var window = new Window { Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, Options(view));

        workspace.Open(new OpenDocument(ModuleKind.Sheets, "sheet", new Panel(), new UndoStack()));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, Options(view));
        window.Close();
    }, TestContext.Current.CancellationToken);

    private static int Options(FindPanelView view) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(view).OfType<CheckBox>().Count();

    private sealed class Target(params string[] options) : IFindReplaceTarget
    {
        public IReadOnlyList<FindOption> Options { get; } = [.. options.Select(key => new FindOption(key, key))];

        public string InitialQuery => string.Empty;

        public bool IsReadOnly => false;

        public bool SupportsFindNext => true;

        public string? Summarize(FindRequest request) => null;

        public string FindNext(FindRequest request) => string.Empty;

        public string ReplaceAll(FindRequest request) => string.Empty;
    }
}
