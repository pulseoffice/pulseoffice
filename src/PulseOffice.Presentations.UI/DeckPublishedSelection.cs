using Avalonia.Controls;
using PulseOffice.Presentations;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckPublishedSelection(DeckViewState state, IObjectSelectionKinds kinds)
{
    public void Publish(IDocumentWorkspace? workspace, Control view) =>
        workspace?.UpdateContext(view, context => context with
        {
            Selection = state.EditsMaster ? SelectionKind.None : KindOf(state.Selected),
            SelectedObject = state.EditsMaster ? null : state.Selected?.Id,
        });

    private SelectionKind KindOf(SlideElement? element) => element switch
    {
        null => SelectionKind.Slide,
        ObjectElement placed => kinds.KindOf(placed.Content),
        MediaElement => SelectionKind.Media,
        _ => SelectionKind.Shape,
    };
}
