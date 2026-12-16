using PulseOffice.Document.Commands;

namespace PulseOffice.UI.Controls.Panels;

public sealed record ListPanelRow(string Key, string Title, string? Detail = null)
{
    public string? Group { get; init; }

    public bool CanGoTo { get; init; } = true;
}

public sealed record ListPanelAction(string Key, string Icon, string Tip)
{
    public bool NeedsRow { get; init; } = true;

    public bool StartsGroup { get; init; }
}

public interface IListPanelSource
{
    string Name { get; }

    string EmptyText { get; }

    string? Hint => null;

    IReadOnlyList<ListPanelAction> Actions { get; }

    string? DefaultAction => null;

    UndoStack? History { get; }

    IReadOnlyList<ListPanelRow> Rows();

    bool CanAct(string action, ListPanelRow? row) => true;

    Task ActAsync(string action, ListPanelRow? row, CancellationToken ct);

    void GoTo(ListPanelRow row);

    event EventHandler? Changed;

    event EventHandler? ActionsChanged
    {
        add { }
        remove { }
    }
}

public static class ListPanelActions
{
    public const string GoTo = "goTo";
    public const string New = "new";
    public const string Edit = "edit";
    public const string Rename = "rename";
    public const string Delete = "delete";
    public const string Apply = "apply";
    public const string Fix = "fix";
    public const string Insert = "insert";
}
