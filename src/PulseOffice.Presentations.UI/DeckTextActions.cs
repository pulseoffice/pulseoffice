using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed class DeckTextActions(Presentation deck, ITextCatalog texts, DeckActionRecorder recorder, ITextEditSplice _splice, IParagraphLineMerge _lines, IDeckElementTextRewrite rewriter, IOutlinePlaceholders _bodies)
{
    public void EditText(Slide slide, string elementId, RichText updated, string labelKey = "deck.action.editText")
    {
        if (slide.Find(elementId) is not TextElement current) return;

        var after = Fitted(slide, current with { Text = updated });

        Do(texts[labelKey],
            () => { slide.Replace(after); deck.Raise(); },
            () => { slide.Replace(current); deck.Raise(); });
    }

    public int RewriteTexts(string labelKey, Func<RichText, RichText> text, Func<string, string>? notes = null)
    {
        var elements = deck.Slides
            .SelectMany(slide => slide.Elements.Select(element => (Slide: slide, Before: element)))
            .Select(entry => (entry.Slide, entry.Before, After: rewriter.Rewrite(entry.Before, text)))
            .Where(entry => !ReferenceEquals(entry.After, entry.Before))
            .Select(entry => (entry.Slide, entry.Before, After: Fitted(entry.Slide, entry.After)))
            .ToList();
        var notesChanges = notes is null
            ? []
            : deck.Slides.Select(slide => (Slide: slide, Before: slide.NotesText, Plain: slide.Notes))
                .Select(entry => (entry.Slide, entry.Before, After: notes(entry.Plain) is var edited && edited != entry.Plain ? _splice.Apply(entry.Before, edited) : entry.Before))
                .Where(entry => !ReferenceEquals(entry.After, entry.Before))
                .ToList();

        var changed = elements.Count + notesChanges.Count;
        if (changed == 0 || IsReadOnly) return 0;

        Do(texts[labelKey],
            () =>
            {
                foreach (var entry in elements) entry.Slide.Replace(entry.After);
                foreach (var entry in notesChanges) entry.Slide.NotesText = entry.After;
                deck.Raise();
            },
            () =>
            {
                foreach (var entry in elements) entry.Slide.Replace(entry.Before);
                foreach (var entry in notesChanges) entry.Slide.NotesText = entry.Before;
                deck.Raise();
            });

        return changed;
    }

    public void AppendToText(Slide slide, string elementId, string text) => AppendRun(slide, elementId, new TextRun(text));

    public void AppendRun(Slide slide, string elementId, TextRun run, string labelKey = "deck.action.insertSymbol")
    {
        ArgumentNullException.ThrowIfNull(run);
        if (slide.Find(elementId) is not TextElement te) return;

        var paragraphs = te.Text.Paragraphs.ToList();
        if (paragraphs.Count == 0)
        {
            paragraphs.Add(new TextParagraph(run.Text) { Runs = [run] });
        }
        else
        {
            var last = paragraphs[^1];
            var effective = last.EffectiveRuns();
            var plain = run == new TextRun(run.Text);
            var added = plain && effective.Count > 0 ? effective[^1] with { Text = run.Text, Field = TextFieldKind.None } : run;
            paragraphs[^1] = last.WithRuns([.. effective.Where(kept => kept.Text.Length > 0 || kept.Field != TextFieldKind.None), added]);
        }

        var before = te;
        var after = Fitted(slide, te with { Text = te.Text with { Paragraphs = paragraphs } });

        Do(texts[labelKey],
            () => { slide.Replace(after); deck.Raise(); },
            () => { slide.Replace(before); deck.Raise(); });
    }

    public void AddComment(Slide slide, SlideComment comment)
    {
        Do(texts["deck.action.comment"],
            () => { slide.AddComment(comment); deck.Raise(); },
            () => { slide.RemoveComment(comment.Id); deck.Raise(); });
    }

    public void EditComment(Slide slide, SlideComment before, string text)
    {
        if (before.Text == text) return;

        var after = before with { Text = text };
        Do(texts["deck.action.editComment"],
            () => { slide.ReplaceComment(after); deck.Raise(); },
            () => { slide.ReplaceComment(before); deck.Raise(); });
    }

    public void ResolveComments(IReadOnlyList<(Slide Slide, SlideComment Comment)> threads, bool resolved)
    {
        var before = threads.Where(item => item.Comment.Resolved != resolved).ToList();
        if (before.Count == 0) return;
        var after = before.Select(item => (item.Slide, Comment: item.Comment with { Resolved = resolved })).ToList();
        Do(texts["deck.action.editComment"],
            () => { foreach (var (slide, comment) in after) slide.ReplaceComment(comment); deck.Raise(); },
            () => { foreach (var (slide, comment) in before) slide.ReplaceComment(comment); deck.Raise(); });
    }

    public void RemoveComments(IReadOnlyList<(Slide Slide, SlideComment Comment)> comments)
    {
        if (comments.Count == 0) return;
        var placed = comments.Select(item => (item.Slide, item.Comment, Index: item.Slide.CommentIndex(item.Comment.Id)))
            .Where(item => item.Index >= 0)
            .OrderBy(item => item.Index)
            .ToList();

        Do(texts["deck.action.removeComments"],
            () =>
            {
                foreach (var (slide, comment, _) in placed) slide.RemoveComment(comment.Id);
                deck.Raise();
            },
            () =>
            {
                foreach (var (slide, comment, index) in placed) slide.InsertComment(index, comment);
                deck.Raise();
            });
    }

    public void SetNotes(Slide slide, string notes) => SetNotes(slide, _splice.Apply(slide.NotesText, notes ?? string.Empty));

    public void SetNotes(Slide slide, RichText notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        var before = slide.NotesText;
        var after = notes.IsEmpty ? RichText.Empty(PlaceholderRole.Body) : notes;
        if (before.Paragraphs.SequenceEqual(after.Paragraphs) || (before.IsEmpty && after.IsEmpty)) return;

        Do(texts["deck.action.notes"],
            () => { slide.NotesText = after; deck.RaiseNotes(); },
            () => { slide.NotesText = before; deck.RaiseNotes(); });
    }

    public void SetSlideText(Slide slide, PlaceholderRole role, string text) =>
        SetSlideTexts([(slide, role, text)]);

    public void SetSlideTexts(IReadOnlyList<(Slide Slide, PlaceholderRole Role, string Text)> changes)
    {
        var swaps = new List<(Slide Slide, TextElement Before, TextElement After)>();
        foreach (var (slide, role, text) in changes)
        {
            if (slide.Placeholder(role) is not { } placeholder) continue;
            var before = placeholder.Text;
            var after = _splice.Apply(before, text);
            if (ReferenceEquals(after, before)) continue;
            swaps.Add((slide, placeholder, Fitted(slide, placeholder with { Text = after })));
        }
        if (swaps.Count == 0) return;

        Do(texts["deck.action.editText"],
            () => { foreach (var swap in swaps) swap.Slide.Replace(swap.After); deck.Raise(); },
            () => { foreach (var swap in swaps) swap.Slide.Replace(swap.Before); deck.Raise(); });
    }

    public void SetSlideOutline(IReadOnlyList<(Slide Slide, string Title, IReadOnlyList<OutlineLine> Body)> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var swaps = new List<(Slide Slide, TextElement Before, TextElement After)>();
        foreach (var (slide, title, body) in changes)
        {
            if (slide.Placeholder(PlaceholderRole.Title) is { } heading
                && heading.Text.PlainText != title
                && _lines.Merge(heading.Text, title.Split('\n')) is var retitled && !ReferenceEquals(retitled, heading.Text))
                swaps.Add((slide, heading, Fitted(slide, heading with { Text = retitled })));

            foreach (var (placeholder, part) in _bodies.Split(slide, body))
            {
                var before = placeholder.Text;
                var after = part.Count == 0 && before.IsEmpty ? before : Levelled(_lines.Merge(before, [.. part.Select(line => line.Text)]), part);
                if (ReferenceEquals(after, before)) continue;
                swaps.Add((slide, placeholder, Fitted(slide, placeholder with { Text = after })));
            }
        }
        if (swaps.Count == 0) return;

        Do(texts["deck.action.editText"],
            () => { foreach (var swap in swaps) swap.Slide.Replace(swap.After); deck.Raise(); },
            () => { foreach (var swap in swaps.AsEnumerable().Reverse()) swap.Slide.Replace(swap.Before); deck.Raise(); });
    }

    private RichText Levelled(RichText text, IReadOnlyList<OutlineLine> body)
    {
        if (text.Paragraphs.Count != body.Count) return text;
        if (text.Paragraphs.Select((paragraph, index) => paragraph.BulletLevel == body[index].Level).All(same => same)) return text;
        return text with { Paragraphs = [.. text.Paragraphs.Select((paragraph, index) => paragraph with { BulletLevel = body[index].Level })] };
    }

    private bool IsReadOnly => recorder.IsReadOnly;

    private void Do(string description, Action redo, Action undo) => recorder.Do(description, redo, undo);

    private T Fitted<T>(Slide slide, T element) where T : SlideElement => recorder.Fitted(slide, element);
}
