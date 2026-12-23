using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class DeckSectionActions(Presentation deck, UndoStack history, ITextCatalog texts, DeckActionRecorder recorder, DeckSlideActions slides, ISectionReordering reordering, ISlideSections sections)
{
    public bool CanMove(int section, int offset) => reordering.CanMove(deck, section, offset);

    public int IndexOf(SlideSectionHeader header)
    {
        ArgumentNullException.ThrowIfNull(header);
        return header.Empty is { } empty
            ? reordering.IndexOf(deck, empty.Name, empty.Id, null)
            : reordering.IndexOf(deck, header.Name, null, header.StartSlide);
    }

    public int IndexAt(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return sections.StartOf(deck.Slides, slide) is { } start ? reordering.IndexOf(deck, start.SectionName ?? string.Empty, start.SectionId, start) : -1;
    }

    public void Move(int section, int offset)
    {
        if (recorder.IsReadOnly || reordering.Moved(deck, section, offset) is not { } after) return;
        var orderBefore = deck.Slides.ToList();
        var emptiesBefore = deck.EmptySections.ToList();
        var focus = sections.Ordered(deck)[section].Slides.FirstOrDefault();

        recorder.Do(texts["deck.action.moveSection"],
            () => Arrange(after.Slides, after.EmptySections, focus),
            () => Arrange(orderBefore, emptiesBefore, focus));
    }

    public int SlidesIn(Slide start) =>
        sections.Ordered(deck).FirstOrDefault(section => section.Slides.Count > 0 && ReferenceEquals(section.Slides[0], start))?.Slides.Count ?? 0;

    public bool CanRemoveWithSlides(Slide start) =>
        sections.Ordered(deck).FirstOrDefault(section => section.Slides.Count > 0 && ReferenceEquals(section.Slides[0], start)) is { } found
            && found.Slides.Count < deck.Slides.Count;

    public void RemoveWithSlides(Slide start)
    {
        ArgumentNullException.ThrowIfNull(start);
        if (recorder.IsReadOnly || !CanRemoveWithSlides(start)) return;
        var section = sections.Ordered(deck).First(each => each.Slides.Count > 0 && ReferenceEquals(each.Slides[0], start));
        using var step = history.BeginLabelledStep(texts["deck.action.removeSectionWithSlides"]);
        foreach (var slide in section.Slides.ToList()) slides.DeleteSlide(slide);
        if (deck.EmptySections.LastOrDefault(empty => string.Equals(empty.Name, section.Name, StringComparison.Ordinal) && string.Equals(empty.Id, section.Id, StringComparison.Ordinal)) is { } left)
            slides.RemoveEmptySection(left);
    }

    private void Arrange(IReadOnlyList<Slide> order, IReadOnlyList<EmptySection> empties, Slide? focus)
    {
        for (var index = 0; index < order.Count; index++)
        {
            var at = deck.IndexOf(order[index]);
            if (at >= 0 && at != index) deck.Move(at, index);
        }
        deck.EmptySections.Clear();
        deck.EmptySections.AddRange(empties);
        deck.Raise();
        if (focus is not null) recorder.Focus(focus);
    }
}
