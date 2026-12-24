using PulseOffice.Document.Comparison;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Revisions;

public interface IDocumentComparison
{
    int Compare(TextDocument current, TextDocument original, UndoStack history, RevisionSignature signature);

    int Merge(TextDocument current, TextDocument other, UndoStack history, RevisionSignature signature);
}

public sealed class DocumentComparison(
    IBlockTree tree,
    IStoryCatalog stories,
    IParagraphText text,
    ISequenceDiff diff,
    ITextTokens tokens,
    IChangeMarking marking,
    ITrackedEditing tracked,
    IParagraphAlignment alignment) : IDocumentComparison
{
    private sealed record WordEdit(int OldStart, int OldEnd, int NewStart, int NewEnd);

    private sealed record WordSame(int OldStart, int NewStart, int Length);

    public int Compare(TextDocument current, TextDocument original, UndoStack history, RevisionSignature signature)
    {
        if (current.Changes.All.Count > 0) throw new InvalidOperationException("Compare needs a document without pending tracked changes.");
        var mine = tree.Paragraphs(current.Body).ToList();
        var theirs = tree.Paragraphs(original.Body).ToList();
        var stretches = alignment.Align(theirs, mine);
        var before = current.Changes.All.Count;
        var recording = current.Changes.IsRecording;
        current.Changes.IsRecording = false;
        try
        {
            var recorder = new EditRecorder(current, "compare-documents");
            foreach (var stretch in stretches)
            {
                if (stretch.Paired)
                {
                    var paragraph = mine[stretch.Inserted[0]];
                    var source = theirs[stretch.Deleted[0]];
                    if (!stretch.Equal) MarkWords(current, recorder, paragraph, source, signature);
                    MarkFormats(current, recorder, paragraph, source, signature);
                    continue;
                }
                foreach (var index in stretch.Inserted) MarkParagraph(current, recorder, mine, index, signature);
                var gone = stretch.Deleted.Select(index => theirs[index]).ToList();
                if (gone.Count > 0) MarkGone(current, recorder, mine, stretch.NewStart + stretch.Inserted.Count, gone, signature);
            }
            recorder.Commit(history);
        }
        finally
        {
            current.Changes.IsRecording = recording;
        }
        return current.Changes.All.Count - before;
    }

    public int Merge(TextDocument current, TextDocument other, UndoStack history, RevisionSignature signature)
    {
        var mine = tree.Paragraphs(current.Body).ToList();
        var theirs = tree.Paragraphs(other.Body).ToList();
        var stretches = alignment.Align(mine, theirs)
            .Where(stretch => !stretch.Equal || !SameFormatting(mine[stretch.Deleted[0]], theirs[stretch.Inserted[0]])).ToList();
        if (stretches.Count == 0) return 0;
        var before = current.Changes.All.Count;
        using var transaction = history.BeginTransaction("merge-documents");
        foreach (var stretch in Enumerable.Reverse(stretches))
        {
            if (stretch.Paired)
            {
                var paragraph = mine[stretch.Deleted[0]];
                var source = theirs[stretch.Inserted[0]];
                if (!stretch.Equal) MergeWords(current, other, history, paragraph, source, signature);
                MergeFormats(current, history, paragraph, source, signature);
                continue;
            }
            var removed = stretch.Deleted.Select(index => mine[index]).ToList();
            if (removed.Count > 0) RemoveParagraphs(current, history, mine, removed, signature);
            var added = stretch.Inserted.Select(index => theirs[index]).ToList();
            if (added.Count > 0) AddParagraphs(current, history, mine, stretch.OldStart - 1, stretch.OldStart, added, signature);
        }
        return current.Changes.All.Count - before;
    }

    private void MarkFormats(TextDocument current, EditRecorder recorder, ParagraphBlock mine, ParagraphBlock theirs, RevisionSignature signature)
    {
        var spans = mine.Text == theirs.Text ? [new WordSame(0, 0, mine.Length)] : Same(theirs.Text, mine.Text);
        var oldLooks = Looks(theirs);
        var newLooks = Looks(mine);
        foreach (var span in spans)
        {
            var at = 0;
            while (at < span.Length)
            {
                if (Equals(oldLooks[span.OldStart + at], newLooks[span.NewStart + at])) { at++; continue; }
                var from = at;
                while (at < span.Length && !Equals(oldLooks[span.OldStart + at], newLooks[span.NewStart + at])) at++;
                marking.AddFormat(current, recorder, mine, span.NewStart + from, span.NewStart + at, text.Slice(theirs.State, span.OldStart + from, span.OldStart + at), signature);
            }
        }
        if (!SameParagraph(mine.Content, theirs.Content))
            marking.AddParagraphFormat(current, recorder, mine, theirs.Content, signature);
    }

    private void MergeFormats(TextDocument current, UndoStack history, ParagraphBlock paragraph, ParagraphBlock source, RevisionSignature signature)
    {
        if (paragraph.Text != source.Text || SameFormatting(paragraph, source)) return;
        var previous = new ParagraphBlock(paragraph.Id, paragraph.Content);
        var recorder = new EditRecorder(current, "merge-documents");
        recorder.Touch(paragraph);
        paragraph.State = paragraph.State with { Content = source.Content };
        MarkFormats(current, recorder, paragraph, previous, signature);
        recorder.Commit(history);
    }

    private bool SameFormatting(ParagraphBlock left, ParagraphBlock right) =>
        left.Text == right.Text && SameParagraph(left.Content, right.Content) && Looks(left).SequenceEqual(Looks(right));

    private static bool SameParagraph(TextParagraph left, TextParagraph right) =>
        Bare(left) == Bare(right) && (left.TabStops ?? []).SequenceEqual(right.TabStops ?? []);

    private static TextParagraph Bare(TextParagraph paragraph) => paragraph with { Text = string.Empty, Runs = Array.Empty<TextRun>(), TabStops = null };

    private TextRun?[] Looks(ParagraphBlock paragraph)
    {
        var result = new TextRun?[paragraph.Length];
        var at = 0;
        foreach (var run in text.Runs(paragraph.Content))
        {
            var look = run with { Text = string.Empty };
            for (var i = 0; i < run.Text.Length && at < result.Length; i++) result[at++] = look;
        }
        return result;
    }

    private IReadOnlyList<WordSame> Same(string before, string after)
    {
        var old = tokens.Split(before);
        var fresh = tokens.Split(after);
        var same = new List<WordSame>();
        var oldAt = 0;
        var newAt = 0;
        foreach (var step in diff.Compare(old, fresh, StringComparer.Ordinal, tokens.Weight))
        {
            switch (step.Operation)
            {
                case DiffOperation.Equal:
                    same.Add(new WordSame(oldAt, newAt, old[step.OldIndex].Length));
                    oldAt += old[step.OldIndex].Length;
                    newAt += fresh[step.NewIndex].Length;
                    break;
                case DiffOperation.Deleted:
                    oldAt += old[step.OldIndex].Length;
                    break;
                default:
                    newAt += fresh[step.NewIndex].Length;
                    break;
            }
        }
        return same;
    }

    private IReadOnlyList<WordEdit> Words(string before, string after)
    {
        var old = tokens.Split(before);
        var fresh = tokens.Split(after);
        var steps = diff.Compare(old, fresh, StringComparer.Ordinal, tokens.Weight);
        var edits = new List<WordEdit>();
        var oldAt = 0;
        var newAt = 0;
        WordEdit? open = null;
        foreach (var step in steps)
        {
            switch (step.Operation)
            {
                case DiffOperation.Equal:
                    if (open is not null) edits.Add(open);
                    open = null;
                    oldAt += old[step.OldIndex].Length;
                    newAt += fresh[step.NewIndex].Length;
                    break;
                case DiffOperation.Deleted:
                    open ??= new WordEdit(oldAt, oldAt, newAt, newAt);
                    oldAt += old[step.OldIndex].Length;
                    open = open with { OldEnd = oldAt };
                    break;
                default:
                    open ??= new WordEdit(oldAt, oldAt, newAt, newAt);
                    newAt += fresh[step.NewIndex].Length;
                    open = open with { NewEnd = newAt };
                    break;
            }
        }
        if (open is not null) edits.Add(open);
        return edits;
    }

    private void MarkWords(TextDocument current, EditRecorder recorder, ParagraphBlock mine, ParagraphBlock theirs, RevisionSignature signature)
    {
        foreach (var edit in Words(theirs.Text, mine.Text))
        {
            if (edit.OldEnd > edit.OldStart)
            {
                var runs = text.Slice(theirs.State, edit.OldStart, edit.OldEnd);
                var removed = new ParagraphBlock(current.NextId("p"), theirs.Content.WithRuns(runs));
                marking.AddDeletion(current, recorder, new DocumentPosition(mine.Id, edit.NewStart), new BlockContainer([removed]), signature);
            }
            if (edit.NewEnd > edit.NewStart)
                marking.AddInsertion(current, recorder, new DocumentPosition(mine.Id, edit.NewStart), new DocumentPosition(mine.Id, edit.NewEnd), signature);
        }
    }

    private void MarkParagraph(TextDocument current, EditRecorder recorder, IReadOnlyList<ParagraphBlock> mine, int index, RevisionSignature signature)
    {
        var paragraph = mine[index];
        if (index > 0 && Siblings(current, mine[index - 1], paragraph))
            marking.AddInsertion(current, recorder, new DocumentPosition(mine[index - 1].Id, mine[index - 1].Length), new DocumentPosition(paragraph.Id, paragraph.Length), signature);
        else if (index + 1 < mine.Count && Siblings(current, paragraph, mine[index + 1]))
            marking.AddInsertion(current, recorder, new DocumentPosition(paragraph.Id, 0), new DocumentPosition(mine[index + 1].Id, 0), signature);
        else if (paragraph.Length > 0)
            marking.AddInsertion(current, recorder, new DocumentPosition(paragraph.Id, 0), new DocumentPosition(paragraph.Id, paragraph.Length), signature);
    }

    private void MarkGone(TextDocument current, EditRecorder recorder, IReadOnlyList<ParagraphBlock> mine, int next, IReadOnlyList<ParagraphBlock> gone, RevisionSignature signature)
    {
        var copies = gone.Select(paragraph => (Block)new ParagraphBlock(current.NextId("p"), paragraph.Content)).ToList();
        if (next < mine.Count)
        {
            marking.AddDeletion(current, recorder, new DocumentPosition(mine[next].Id, 0),
                new BlockContainer([.. copies, new ParagraphBlock(current.NextId("p"), string.Empty)]), signature);
            return;
        }
        if (mine.Count == 0) return;
        var last = mine[^1];
        marking.AddDeletion(current, recorder, new DocumentPosition(last.Id, last.Length),
            new BlockContainer([new ParagraphBlock(current.NextId("p"), string.Empty), .. copies]), signature);
    }

    private void MergeWords(TextDocument current, TextDocument other, UndoStack history, ParagraphBlock mine, ParagraphBlock theirs, RevisionSignature signature)
    {
        foreach (var edit in Words(mine.Text, theirs.Text).Reverse())
        {
            if (edit.NewEnd > edit.NewStart)
            {
                var words = new ParagraphBlock(current.NextId("p"), theirs.Content.WithRuns(text.Slice(theirs.State, edit.NewStart, edit.NewEnd)));
                tracked.Paste(current, history, new DocumentPosition(mine.Id, edit.OldEnd), new DocumentFragment(new BlockContainer([words]), other.Styles, [], [], []), signature);
            }
            if (edit.OldEnd > edit.OldStart)
                tracked.Delete(current, history, DocumentRange.In(mine.Id, edit.OldStart, edit.OldEnd), signature);
        }
    }

    private void AddParagraphs(TextDocument current, UndoStack history, IReadOnlyList<ParagraphBlock> mine, int previous, int next, IReadOnlyList<ParagraphBlock> added, RevisionSignature signature)
    {
        var lines = added.Select(paragraph => paragraph.Text).ToList();
        if (previous >= 0 && previous < mine.Count)
        {
            var anchor = mine[previous];
            tracked.InsertText(current, history, new DocumentPosition(anchor.Id, anchor.Length), "\n" + string.Join("\n", lines), signature);
            var location = stories.Find(current, anchor.Id).Location;
            Adopt(current, history, location.Container, location.Index + 1, added);
        }
        else if (next >= 0 && next < mine.Count)
        {
            tracked.InsertText(current, history, new DocumentPosition(mine[next].Id, 0), string.Join("\n", lines) + "\n", signature);
            var location = stories.Find(current, mine[next].Id).Location;
            var first = location.Container[location.Index] is ParagraphBlock held && held.Text == lines[0] && mine[next].Text != lines[0] ? location.Index : location.Index - added.Count;
            Adopt(current, history, location.Container, first, added);
        }
    }

    private void Adopt(TextDocument current, UndoStack history, BlockContainer container, int first, IReadOnlyList<ParagraphBlock> added)
    {
        var recorder = new EditRecorder(current, "merge-documents");
        for (var i = 0; i < added.Count; i++)
        {
            if (first + i < 0 || first + i >= container.Count || container[first + i] is not ParagraphBlock target || target.Text != added[i].Text) continue;
            recorder.Touch(target);
            target.State = target.State with { Content = added[i].Content };
        }
        recorder.Commit(history);
    }

    private void RemoveParagraphs(TextDocument current, UndoStack history, IReadOnlyList<ParagraphBlock> mine, IReadOnlyList<ParagraphBlock> removed, RevisionSignature signature)
    {
        var first = removed[0];
        var last = removed[^1];
        var index = mine.ToList().IndexOf(first);
        var after = mine.ToList().IndexOf(last) + 1;
        if (index > 0 && Siblings(current, mine[index - 1], last))
        {
            var previous = mine[index - 1];
            tracked.Delete(current, history, new DocumentRange(new DocumentPosition(previous.Id, previous.Length), new DocumentPosition(last.Id, last.Length)), signature);
        }
        else if (after < mine.Count && Siblings(current, first, mine[after]))
        {
            tracked.Delete(current, history, new DocumentRange(new DocumentPosition(first.Id, 0), new DocumentPosition(mine[after].Id, 0)), signature);
        }
    }

    private bool Siblings(TextDocument document, ParagraphBlock first, ParagraphBlock second) =>
        ReferenceEquals(stories.Find(document, first.Id).Location.Container, stories.Find(document, second.Id).Location.Container);
}
