using Avalonia.Controls;
using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class StyleEditingPanelTests
{
    private sealed class Host : ISidePanelHost
    {
        public List<SidePanelPage> Registered { get; } = [];

        public List<string> Shown { get; } = [];

        public bool IsOpen { get; private set; }

        public IReadOnlyList<string> Pages => [.. Registered.Select(page => page.Key)];

        public event EventHandler? Changed;

        public void Register(SidePanelPage page) => Registered.Add(page);

        public void Unregister(string key) => Registered.RemoveAll(page => page.Key == key);

        public void Show(string key)
        {
            IsOpen = true;
            Shown.Add(key);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Toggle() => IsOpen = !IsOpen;

        public void Close() => IsOpen = false;
    }

    private sealed class Editor : UserControl, ILivePreviewContent
    {
        public event EventHandler<object?>? Completed;

        public event EventHandler? PreviewChanged;

        public string Value { get; set; } = string.Empty;

        public object? PreviewResult() => Value;

        public void Change(string value)
        {
            Value = value;
            PreviewChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Finish(object? value) => Completed?.Invoke(this, value);
    }

    private static readonly TextCatalog Texts = new(UiLanguage.English);

    [Fact]
    public Task Sections_replace_tabs_and_the_first_one_is_open() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var panel = new FormSectionsPanel("Heading",
        [
            new FormTab("Font", string.Empty, [new TextField("font", "Font", "Serif")]),
            new FormTab("Indents", string.Empty, [new CheckField("keep", "Keep", true)]),
        ], Texts);
        object? answer = null;
        panel.Completed += (_, value) => answer = value;

        Assert.Equal(["Font", "Indents"], panel.SectionTitles);
        var preview = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object>>(panel.PreviewResult());
        Assert.Equal("Serif", preview["font"]);
        await panel.ConfirmAsync();
        Assert.Equal(true, Assert.IsAssignableFrom<IReadOnlyDictionary<string, object>>(answer)["keep"]);
    }, CancellationToken.None);

    [Fact]
    public Task The_document_shows_each_change_and_cancel_leaves_no_step() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var history = new UndoStack();
        var shown = string.Empty;
        var editor = new Editor();
        var host = new Host();
        var editing = new LivePreviewPanels(new SidePanelDialogs(host)).EditAsync<string>(history, "styles.edit", "style", editor,
            value =>
            {
                var before = shown;
                shown = value;
                history.Push(new DelegateAction("style", () => shown = value, () => shown = before));
            }, CancellationToken.None);

        editor.Change("bold");
        Assert.Equal("bold", shown);
        editor.Change("italic");
        Assert.Equal("italic", shown);
        Assert.Single(history.DoneDescriptions);
        editor.Finish(null);

        Assert.Null(await editing);
        Assert.Equal(string.Empty, shown);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
    }, CancellationToken.None);

    [Fact]
    public Task Finishing_returns_to_the_styles_page() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var host = new Host();
        host.Register(new SidePanelPage("styles", () => new Border()));
        var editor = new Editor();
        var shown = new SidePanelDialogs(host).ShowAsync<string>("styles.edit", editor, CancellationToken.None, "styles");

        editor.Finish("done");

        Assert.Equal("done", await shown);
        Assert.True(host.IsOpen);
        Assert.Equal("styles", host.Shown[^1]);
        Assert.Equal(["styles"], host.Pages);
    }, CancellationToken.None);
}
