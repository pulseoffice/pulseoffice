using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FlowModalsTests
{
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

    private sealed class Dialogs(Func<Control, object?> answer) : IDialogService
    {
        public List<(Control Content, DialogOptions Options)> Shown { get; } = [];

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown.Add((content, options));
            return Task.FromResult(answer(content) is TResult result ? result : default);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => ShowAsync<object>(content, options, ct);

        public void Close(object? result)
        {
        }
    }

    [Fact]
    public Task A_flow_opens_as_a_wide_modal_with_its_title() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var dialogs = new Dialogs(_ => "done");
        var content = new Editor();

        var answer = await new FlowModals(dialogs).ShowAsync<string>(content, "panel.mailMerge.title", CancellationToken.None);

        Assert.Equal("done", answer);
        var (shown, options) = Assert.Single(dialogs.Shown);
        Assert.Same(content, shown);
        Assert.Equal("panel.mailMerge.title", options.TitleKey);
        Assert.Equal(FlowModals.FlowWidth, options.PreferredWidth);
        Assert.Equal(FlowModals.FlowHeight, options.PreferredHeight);
    }, CancellationToken.None);

    [Fact]
    public Task A_live_modal_previews_on_the_document_and_leaves_one_step_to_the_caller() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var history = new UndoStack();
        var shown = string.Empty;
        var seen = new List<string>();
        var dialogs = new Dialogs(content =>
        {
            var editor = (Editor)content;
            editor.Change("bold");
            seen.Add(shown);
            editor.Change("italic");
            seen.Add(shown);
            seen.Add(history.DoneDescriptions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return editor.Value;
        });

        var answer = await new LivePreviewModals(new FlowModals(dialogs)).EditAsync<string>(history, "panel.subtotals.title", "subtotals", new Editor(),
            value =>
            {
                var before = shown;
                shown = value;
                history.Push(new DelegateAction("subtotals", () => shown = value, () => shown = before));
            }, CancellationToken.None);

        Assert.Equal(["bold", "italic", "1"], seen);
        Assert.Equal("italic", answer);
        Assert.Equal(string.Empty, shown);
        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Equal("panel.subtotals.title", Assert.Single(dialogs.Shown).Options.TitleKey);
    }, CancellationToken.None);

    [Fact]
    public Task Ctrl_Enter_in_a_multi_line_box_advances_and_plain_Enter_does_not() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var sql = new TextBox { AcceptsReturn = true };
        object? finished = null;
        var flow = new StepFlowView([new FlowStep("one", sql), new FlowStep("two", new Border())], "done",
            () => Task.FromResult<object?>("merged"), new TextCatalog(UiLanguage.English));
        flow.Completed += (_, value) => finished = value;
        var window = new Window { Content = flow };
        window.Show();

        sql.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, Source = sql });
        Assert.Equal(0, flow.Current);
        sql.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, KeyModifiers = KeyModifiers.Control, Source = sql });
        Assert.Equal(1, flow.Current);
        flow.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter, KeyModifiers = KeyModifiers.Control, Source = flow });
        Assert.Equal("merged", finished);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);
}
