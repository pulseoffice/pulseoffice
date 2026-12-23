namespace PulseOffice.Presentations.UI;

internal sealed class DeckObjectInsertion(DeckViewState state, IDeckViewHost host, IDeckImagePlacement placement, IPicturePlaceholders pictures)
{
    public bool InsertImageBytes(byte[] data, string name, string? linkPath = null)
    {
        if (state.Mode == DeckViewMode.Master && state.MasterSurface is { } surface)
        {
            if (placement.Element(state.Deck, surface.Slide, data, name, linkPath) is not { } placed) return false;
            surface.Place(placed);
            return true;
        }
        if (state.Current is not { } slide || placement.Element(state.Deck, slide, data, name, linkPath) is not { } element) return false;
        if (pictures.Target(slide, state.Selected) is { } placeholder)
        {
            var filled = pictures.Fill(placeholder, element);
            state.Actions.ReplaceElementsWith(slide, [placeholder.Id], filled, "deck.action.insertPicture");
            host.SelectElements([filled]);
            return true;
        }
        state.Actions.InsertObject(slide, element);
        host.SelectElements([element]);
        return true;
    }
}
