namespace PulseOffice.Presentations.UI;

internal sealed record DeckAnnouncedFacets(string? SlideId, bool HasNotes, string? Undo, string? Redo);

internal sealed class DeckAnnouncer(DeckViewState state, DeckActions actions, IActiveDeckContext context)
{
    private DeckAnnouncedFacets? _announced;

    public void Announce()
    {
        _announced = Facets();
        if (state.Target is { } target) context.Reannounce(target);
    }

    public void AnnounceIfChanged()
    {
        if (Facets() != _announced) Announce();
    }

    private DeckAnnouncedFacets Facets() => new(
        state.Current?.Id,
        state.Current is { } slide && !slide.NotesText.IsEmpty,
        actions.History.UndoDescription,
        actions.History.RedoDescription);
}
