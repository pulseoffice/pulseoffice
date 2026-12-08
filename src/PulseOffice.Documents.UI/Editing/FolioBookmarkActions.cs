using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Navigation;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioBookmarkActions
{
    Task ManageAsync(FolioEditor editor, CancellationToken ct);

    Task RenameAsync(FolioEditor editor, string name, CancellationToken ct);

    bool Rename(FolioEditor editor, string name, string newName);

    bool Delete(FolioEditor editor, string name);

    bool Go(FolioEditor editor, string name);
}

public sealed class FolioBookmarkActions(
    IBookmarkCatalog catalog,
    IBookmarkEditing editing,
    IFolioNavigation navigation,
    IFolioForms forms,
    IFolioFieldRefresh fields,
    IStatusBarService status,
    ITextCatalog texts) : IFolioBookmarkActions
{
    private const string GoAction = "go";
    private const string RenameAction = "rename";
    private const string DeleteAction = "delete";

    private readonly IReadOnlyList<string> _actions = [GoAction, RenameAction, DeleteAction];

    public async Task ManageAsync(FolioEditor editor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var names = Names(editor);
        if (names.Count == 0)
        {
            status.Report(texts["folio.bookmarks.none"], NotificationSeverity.Warning);
            return;
        }
        FormField[] fields =
        [
            new ChoiceField("bookmark", texts["folio.bookmarks.list"], names),
            new ChoiceField("action", texts["folio.bookmarks.action"], [.. _actions.Select(action => texts["folio.bookmarks.action." + action])]),
            new TextField("name", texts["folio.bookmarks.newName"]) { ShownWhen = values => values.Choice("action", _actions.Count) == 1 },
        ];
        if (await forms.AskAsync("command.folio.edit.bookmarks.title", "folio.bookmarks.explanation", fields, ct).ConfigureAwait(true) is not { } values) return;
        var name = names[values.Choice("bookmark", names.Count)];
        _ = _actions[values.Choice("action", _actions.Count)] switch
        {
            GoAction => Go(editor, name),
            RenameAction => Rename(editor, name, values.Text("name")),
            _ => Delete(editor, name),
        };
    }

    public async Task RenameAsync(FolioEditor editor, string name, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(editor);
        FormField[] fields = [new TextField("name", texts["folio.bookmarks.newName"], name)];
        if (await forms.AskAsync("folio.bookmarks.rename.title", "folio.bookmarks.rename.explanation", fields, ct).ConfigureAwait(true) is not { } values) return;
        Rename(editor, name, values.Text("name"));
    }

    public bool Rename(FolioEditor editor, string name, string newName)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (!Editable(editor)) return false;
        var problem = editing.CheckRename(editor.Document, name, newName);
        if (problem != BookmarkNameProblem.None)
        {
            status.Report(texts.Format("folio.bookmarks.refused." + problem.ToString().ToLowerInvariant(), newName.Trim()), NotificationSeverity.Warning);
            return false;
        }
        return editor.Change(() => editing.Rename(editor.Document, editor.History, name, newName));
    }

    public bool Delete(FolioEditor editor, string name)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (!Editable(editor)) return false;
        if (catalog.Bookmarks(editor.Document).All(bookmark => bookmark.Name != name))
        {
            status.Report(texts.Format("folio.bookmarks.refused.missing", name), NotificationSeverity.Warning);
            return false;
        }
        var referrers = editing.Referrers(editor.Document, name);
        return editor.Change(() =>
        {
            using (editor.History.BeginTransaction("delete-bookmark"))
            {
                editing.Delete(editor.Document, editor.History, name);
                if (referrers.Count > 0) fields.UpdateFields(editor, referrers);
            }
        });
    }

    public bool Go(FolioEditor editor, string name)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (catalog.Bookmarks(editor.Document).FirstOrDefault(bookmark => bookmark.Name == name) is not { } bookmark)
        {
            status.Report(texts.Format("folio.bookmarks.refused.missing", name), NotificationSeverity.Warning);
            return false;
        }
        return navigation.Go(editor, new NavigationTarget(bookmark.ParagraphId, bookmark.Offset));
    }

    private bool Editable(FolioEditor editor)
    {
        if (!editor.ReadOnly()) return true;
        status.Report(texts["folio.bookmarks.refused.readOnly"], NotificationSeverity.Warning);
        return false;
    }

    private List<string> Names(FolioEditor editor) =>
        [.. catalog.Bookmarks(editor.Document).Select(bookmark => bookmark.Name).Where(name => !name.StartsWith('_')).Distinct(StringComparer.Ordinal)];
}
