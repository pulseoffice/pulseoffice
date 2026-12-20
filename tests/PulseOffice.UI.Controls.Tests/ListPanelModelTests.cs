using PulseOffice.Document.Commands;
using PulseOffice.UI.Controls.Panels;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ListPanelModelTests
{
    internal sealed class Source : IListPanelSource
    {
        public List<string> Items { get; } = ["Alpha", "Beta", "Gamma"];

        public List<string> Visited { get; } = [];

        public UndoStack? History { get; set; } = new();

        public string Name => "list";

        public string EmptyText => "empty";

        public IReadOnlyList<ListPanelAction> Actions =>
        [
            new(ListPanelActions.New, "ui.add", "new") { NeedsRow = false },
            new(ListPanelActions.Delete, "ui.delete", "delete"),
        ];

        public event EventHandler? Changed;

        public int Reads { get; private set; }

        public IReadOnlyList<ListPanelRow> Rows() => ++Reads > 0 ? [.. Items.Select(item => new ListPanelRow(item, item, item.ToLowerInvariant()) { CanGoTo = item != "Gamma" })] : [];

        public bool CanAct(string action, ListPanelRow? row) => action != ListPanelActions.Delete || row?.Key != "Alpha";

        public Task ActAsync(string action, ListPanelRow? row, CancellationToken ct)
        {
            var before = Items.ToList();
            if (action == ListPanelActions.Delete && row is not null) Items.Remove(row.Key);
            if (action == ListPanelActions.New) Items.Add("Delta");
            var after = Items.ToList();
            History?.Push(new DelegateAction(action, redo: () => Reset(after), undo: () => Reset(before)));
            return Task.CompletedTask;
        }

        public void GoTo(ListPanelRow row) => Visited.Add(row.Key);

        public void Raise() => Changed?.Invoke(this, EventArgs.Empty);

        private void Reset(List<string> items)
        {
            Items.Clear();
            Items.AddRange(items);
        }
    }

    [Fact]
    public async Task Row_actions_follow_the_selection_and_undo_refreshes_the_list()
    {
        var source = new Source();
        using var model = new ListPanelModel(source);
        model.Attach();

        Assert.Equal("Alpha", model.SelectedKey);
        Assert.False(model.CanAct(ListPanelActions.Delete));
        Assert.True(model.CanAct(ListPanelActions.GoTo));

        model.Select(1);
        Assert.True(await model.ActAsync(ListPanelActions.Delete, CancellationToken.None));
        Assert.Equal(["Alpha", "Gamma"], model.Rows.Select(row => row.Key));
        Assert.Equal("Gamma", model.SelectedKey);
        Assert.False(model.CanAct(ListPanelActions.GoTo));

        source.History!.Undo();
        Assert.Equal(["Alpha", "Beta", "Gamma"], model.Rows.Select(row => row.Key));
        source.History.Redo();
        Assert.Equal(2, model.Rows.Count);
    }

    [Fact]
    public async Task Go_to_search_and_a_new_history_after_a_document_switch()
    {
        var source = new Source();
        using var model = new ListPanelModel(source);
        model.Attach();

        model.Search = "bet";
        Assert.Equal(["Beta"], model.Rows.Select(row => row.Key));
        Assert.True(await model.ActAsync(ListPanelActions.GoTo, CancellationToken.None));
        Assert.Equal(["Beta"], source.Visited);
        model.Search = string.Empty;

        var replaced = new UndoStack();
        source.History = replaced;
        source.Items.Add("Omega");
        source.Raise();
        Assert.Equal(4, model.Rows.Count);

        Assert.True(await model.ActAsync(ListPanelActions.New, CancellationToken.None));
        replaced.Undo();
        Assert.Equal(4, model.Rows.Count);

        model.Detach();
        source.Items.Clear();
        replaced.Redo();
        Assert.Equal(4, model.Rows.Count);
    }

    [Fact]
    public void A_burst_of_history_changes_reads_the_rows_once()
    {
        var source = new Source();
        using var model = new ListPanelModel(source);
        model.Attach();
        var before = source.Reads;

        for (var step = 0; step < 5; step++) source.History!.Push(new DelegateAction("step", redo: () => { }, undo: () => { }));

        Assert.Equal(before, source.Reads);
        Assert.Equal(3, model.Rows.Count);
        Assert.Equal(before + 1, source.Reads);
    }
}
