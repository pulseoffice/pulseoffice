using PulseOffice.Testing;
using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class StepFlowViewTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    [Fact]
    public Task Steps_advance_only_when_ready_go_back_and_finish_with_the_result() => Session.Dispatch(async () =>
    {
        var ready = false;
        var left = 0;
        var view = new StepFlowView(
        [
            new FlowStep("Source", new TextBlock()) { Ready = () => ready, LeaveAsync = () => { left++; return Task.FromResult(true); } },
            new FlowStep("Result", new TextBlock()),
        ], "Finish", () => Task.FromResult<object?>("done"), new TextCatalog(UiLanguage.English));
        object? result = null;
        view.Completed += (_, value) => result = value;

        Assert.False(await view.AdvanceAsync());
        ready = true;
        Assert.True(await view.AdvanceAsync());
        Assert.Equal(1, view.Current);
        Assert.Equal(1, left);
        view.Go(0);
        Assert.Equal(0, view.Current);
        await view.AdvanceAsync();
        await view.FinishAsync();
        Assert.Equal("done", result);
    }, CancellationToken.None);

    [Fact]
    public Task A_refused_leave_keeps_the_step() => Session.Dispatch(async () =>
    {
        var view = new StepFlowView(
        [
            new FlowStep("Source", new TextBlock()) { LeaveAsync = () => Task.FromResult(false) },
            new FlowStep("Result", new TextBlock()),
        ], "Finish", () => Task.FromResult<object?>(null), new TextCatalog(UiLanguage.English));

        Assert.False(await view.AdvanceAsync());
        Assert.Equal(0, view.Current);
        Assert.Equal(2, view.Strip.Steps.Count);
    }, CancellationToken.None);

    [Fact]
    public Task The_live_form_previews_every_change_and_forwards_the_answer() => Session.Dispatch(() =>
    {
        var form = new FormPromptView("x", [new CheckField("a", "A")], new TextCatalog(UiLanguage.English));
        var live = new LivePreviewForm(form);
        var previews = 0;
        live.PreviewChanged += (_, _) => previews++;
        var box = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(form).OfType<CheckBox>().First();
        box.IsChecked = true;

        Assert.Equal(1, previews);
        Assert.Equal(true, ((IReadOnlyDictionary<string, object>)live.PreviewResult()!)["a"]);
        return Task.CompletedTask;
    }, CancellationToken.None);
}
