using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Accessibility;

namespace PulseOffice.Presentations.UI;

internal sealed class FilmstripSelection(DeckViewState state, IDeckViewHost host, Slide slide) : IAccessibleSelectable
{
    public bool IsSelected => ReferenceEquals(state.Current, slide);

    public void Select() => host.Select(slide);
}
