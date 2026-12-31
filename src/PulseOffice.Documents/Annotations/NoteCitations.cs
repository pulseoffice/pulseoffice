using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.Annotations;

public interface INoteCitations
{
    IReadOnlyDictionary<string, string> Of(TextDocument document);
}

public sealed class NoteCitations(IBlockTree tree, IStyleResolver resolver, ISequenceNumerals numerals, INotePages pages) : INoteCitations
{
    public IReadOnlyDictionary<string, string> Of(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var citations = new Dictionary<string, string>(StringComparer.Ordinal);
        if (document.Notes.All.Count == 0) return citations;
        var footnotes = document.Notes.FootnoteSettings;
        var endnotes = document.Notes.EndnoteSettings;
        var slots = footnotes.Restart == NoteNumbering.Page && document.Notes.OfKind(NoteKind.Footnote).Any() ? pages.SlotsOnPage(document) : null;
        var footnoteCount = 0;
        var endnoteCount = 0;
        foreach (var (paragraph, startsRun) in Order(document))
        {
            var chapter = (footnotes.Restart == NoteNumbering.Chapter || endnotes.Restart == NoteNumbering.Chapter)
                && resolver.EffectiveParagraph(document.Styles, paragraph.Content).OutlineLevel == 1;
            if (Restarts(footnotes.Restart, chapter, startsRun)) footnoteCount = 0;
            if (Restarts(endnotes.Restart, chapter, startsRun)) endnoteCount = 0;
            foreach (var mark in paragraph.Marks.OfType<NoteMark>().OrderBy(mark => mark.Offset))
            {
                if (document.Notes.Find(mark.NoteId) is not { } note || citations.ContainsKey(note.Id)) continue;
                var footnote = note.Kind == NoteKind.Footnote;
                var settings = footnote ? footnotes : endnotes;
                var value = settings.StartAt + (footnote ? footnoteCount++ : endnoteCount++);
                if (footnote && slots?.TryGetValue(note.Id, out var slot) == true) value = settings.StartAt + slot;
                citations[note.Id] = note.Citation ?? numerals.Format(value, settings.FormatName);
            }
        }
        return citations;
    }

    private bool Restarts(NoteNumbering restart, bool chapter, bool run) =>
        restart == NoteNumbering.Chapter && chapter || restart == NoteNumbering.Section && run;

    private IEnumerable<(ParagraphBlock Paragraph, bool StartsRun)> Order(TextDocument document)
    {
        var sections = new Dictionary<string, SectionBlock>(StringComparer.Ordinal);
        foreach (var section in document.Body.Blocks.OfType<SectionBlock>().Where(section => !section.Hidden))
            foreach (var paragraph in tree.Paragraphs(section.Content)) sections.TryAdd(paragraph.Id, section);
        var runStarts = document.Body.Blocks.Skip(1).OfType<ParagraphBlock>()
            .Where(paragraph => resolver.EffectiveParagraph(document.Styles, paragraph.Content).PageStyleName is not null)
            .Select(paragraph => paragraph.Id).ToHashSet(StringComparer.Ordinal);
        var first = true;
        SectionBlock? previous = null;
        foreach (var paragraph in tree.Paragraphs(document.Body))
        {
            var block = sections.GetValueOrDefault(paragraph.Id);
            var boundary = !first && !ReferenceEquals(block, previous);
            first = false;
            previous = block;
            yield return (paragraph, boundary || runStarts.Contains(paragraph.Id));
            foreach (var item in document.Objects.AnchoredTo(paragraph.Id))
                if (item.Content.Story is { } story)
                    foreach (var inner in tree.Paragraphs(story)) yield return (inner, false);
        }
    }
}
