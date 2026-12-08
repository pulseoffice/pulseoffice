using PulseOffice.Document.Commands;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Fields;

public enum BookmarkNameProblem
{
    None,
    Empty,
    Taken,
    Missing,
}

public interface IBookmarkEditing
{
    BookmarkNameProblem CheckRename(TextDocument document, string name, string newName);

    DocumentEdit? Rename(TextDocument document, UndoStack history, string name, string newName);

    DocumentEdit? Delete(TextDocument document, UndoStack history, string name);

    int Rename(TextDocument document, EditRecorder recorder, IReadOnlyDictionary<string, string> renamed);

    IReadOnlySet<string> Referrers(TextDocument document, string name);
}

public sealed class BookmarkEditing(IStoryCatalog stories, IFieldRunRewriter rewriter, IBookmarkCatalog bookmarks) : IBookmarkEditing
{
    private const string LinkPrefix = "#";

    public BookmarkNameProblem CheckRename(TextDocument document, string name, string newName)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (string.IsNullOrWhiteSpace(newName)) return BookmarkNameProblem.Empty;
        var names = bookmarks.Bookmarks(document).Select(bookmark => bookmark.Name).ToHashSet(StringComparer.Ordinal);
        if (!names.Contains(name)) return BookmarkNameProblem.Missing;
        return !string.Equals(name, newName, StringComparison.Ordinal) && names.Contains(newName.Trim()) ? BookmarkNameProblem.Taken : BookmarkNameProblem.None;
    }

    public DocumentEdit? Rename(TextDocument document, UndoStack history, string name, string newName)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (CheckRename(document, name, newName) != BookmarkNameProblem.None) return null;
        var recorder = new EditRecorder(document, "rename-bookmark");
        Rename(document, recorder, new Dictionary<string, string>(StringComparer.Ordinal) { [name] = newName.Trim() });
        return recorder.HasChanges ? recorder.Commit(history) : null;
    }

    public DocumentEdit? Delete(TextDocument document, UndoStack history, string name)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(history);
        var recorder = new EditRecorder(document, "delete-bookmark");
        foreach (var paragraph in stories.Paragraphs(document))
        {
            if (!paragraph.Marks.Any(mark => Named(mark, name))) continue;
            recorder.Touch(paragraph);
            paragraph.State = paragraph.State with { Marks = [.. paragraph.Marks.Where(mark => !Named(mark, name))] };
        }
        return recorder.HasChanges ? recorder.Commit(history) : null;
    }

    public int Rename(TextDocument document, EditRecorder recorder, IReadOnlyDictionary<string, string> renamed)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(recorder);
        ArgumentNullException.ThrowIfNull(renamed);
        if (renamed.Count == 0) return 0;
        foreach (var paragraph in stories.Paragraphs(document))
        {
            var marks = paragraph.Marks.Select(mark => mark is BookmarkMark bookmark && renamed.TryGetValue(bookmark.Name, out var name) ? bookmark with { Name = name } : mark).ToList();
            var runs = paragraph.Content.Runs.Select(run => Retarget(run, renamed)).ToList();
            var marksChanged = !marks.SequenceEqual(paragraph.Marks);
            var runsChanged = !runs.SequenceEqual(paragraph.Content.Runs);
            if (!marksChanged && !runsChanged) continue;
            recorder.Touch(paragraph);
            var state = runsChanged ? rewriter.Rewrite(paragraph.State, runs) : paragraph.State;
            paragraph.State = state with { Marks = marks };
        }
        return renamed.Count;
    }

    public IReadOnlySet<string> Referrers(TextDocument document, string name) =>
        stories.Paragraphs(document)
            .Where(paragraph => paragraph.Content.Runs.Any(run => run.Field is TextFieldKind.Bookmark or TextFieldKind.Reference && string.Equals(run.FieldArgument, name, StringComparison.Ordinal)))
            .Select(paragraph => paragraph.Id).ToHashSet(StringComparer.Ordinal);

    private static bool Named(InlineMark mark, string name) => mark is BookmarkMark bookmark && string.Equals(bookmark.Name, name, StringComparison.Ordinal);

    private static TextRun Retarget(TextRun run, IReadOnlyDictionary<string, string> renamed)
    {
        if (run.Field is TextFieldKind.Bookmark or TextFieldKind.Reference && run.FieldArgument is { } argument && renamed.TryGetValue(argument, out var target))
            run = run with { FieldArgument = target };
        if (run.Hyperlink is { } link && link.StartsWith(LinkPrefix, StringComparison.Ordinal) && renamed.TryGetValue(link[LinkPrefix.Length..], out var anchor))
            run = run with { Hyperlink = LinkPrefix + anchor };
        return run;
    }
}
