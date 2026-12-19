namespace PulseOffice.Presentations.UI;

internal sealed class DeckObjectInsertion(DeckViewState state, IDeckViewHost host, IDeckImagePlacement placement)
{
    public bool InsertImageBytes(byte[] data, string name, string? linkPath = null)
    {
        if (state.Current is not { } slide || placement.Element(state.Deck, slide, data, name, linkPath) is not { } element) return false;
        state.Actions.InsertObject(slide, element);
        host.SelectElements([element]);
        return true;
    }
}
