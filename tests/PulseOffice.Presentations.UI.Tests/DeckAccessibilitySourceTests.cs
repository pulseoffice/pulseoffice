using PulseOffice.Foundation.Zoom;
using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Panels;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckAccessibilitySourceTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    private sealed class AnsweringDialogs(string answer) : IDialogService
    {
        public bool IsDialogOpen => false;
        public Task<TResult?> ShowAsync<TResult>(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) =>
            Task.FromResult((TResult?)(object)new Dictionary<string, object> { ["value"] = answer });
        public Task ShowAsync(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;
        public void Close(object? result) { }
    }

    [Fact]
    public Task A_slide_without_a_title_is_fixed_from_the_panel_in_one_undo_step() => Session.Dispatch(async () =>
    {
        var deck = new Presentation();
        deck.Properties.Title = "Deck";
        var history = new UndoStack();
        var actions = new DeckActions(deck, history, new SlideFactory(), new FakeTextCatalog());
        var slide = actions.AddSlide(SlideLayout.Blank, -1)!;
        var context = new ActiveDeckContext();
        context.Attach(new DeckTarget(deck, actions, () => slide, () => 0, () => { },
            _ => { }, () => false, () => null, () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));
        var source = new DeckAccessibilitySource(context, new AlternativeTextCheck(), new AnsweringDialogs("Introduction"), new FakeTextCatalog());
        using var model = new ListPanelModel(source);
        model.Attach();

        var key = $"{deck.Slides.ToList().IndexOf(slide)}:slide";
        var rows = model.Rows.Count;
        model.Select(key);
        Assert.Equal(key, model.SelectedKey);
        Assert.True(await model.ActAsync(ListPanelActions.Fix, CancellationToken.None));

        Assert.Equal("Introduction", slide.Name);
        Assert.Equal(rows - 1, model.Rows.Count);
        history.Undo();
        Assert.True(string.IsNullOrEmpty(slide.Name));
        Assert.Equal(rows, model.Rows.Count);
    }, CancellationToken.None);
}
