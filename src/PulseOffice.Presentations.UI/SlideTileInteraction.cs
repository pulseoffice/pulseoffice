using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace PulseOffice.Presentations.UI;

internal sealed class SlideTileInteraction(DeckViewState state, IDeckViewHost host, PulseOffice.UI.Controls.Services.IContextMenuFactory contextMenus,
    SlideDragSession drag, Func<Visual?> panel, Func<IReadOnlyList<Control>> frames)
{
    public const string MenuRoot = "slide";

    public event EventHandler<MouseButton>? Released;

    public void Attach(Border frame, Slide slide)
    {
        frame.PointerPressed += (_, e) =>
        {
            if (panel() is { } root && e.GetCurrentPoint(frame).Properties.IsLeftButtonPressed)
                drag.Begin(slide, e.GetPosition(root), drag.PlatformSlop(e.Pointer.Type));
        };
        frame.PointerMoved += (_, e) =>
        {
            if (panel() is { } root && drag.From >= 0) drag.Track(root, e.GetPosition(root), frames());
        };
        frame.PointerCaptureLost += (_, _) => drag.Cancel();
        frame.PointerReleased += (_, e) => Release(frame, slide, e);
    }

    private void Release(Border frame, Slide slide, PointerReleasedEventArgs e)
    {
        var button = e.InitialPressMouseButton;
        Released?.Invoke(frame, button);
        if (button == MouseButton.Left && panel() is { } root && drag.Finish(root, e.GetPosition(root), frames())) return;
        if (button == MouseButton.Right)
        {
            OpenMenu(slide, () => (FocusTarget() ?? frame).Focus());
            return;
        }
        if (button != MouseButton.Left) return;
        state.Slides.Pick(state.Deck, slide, state.Slides.PickFor(e.KeyModifiers));
        host.Select(state.Slides.Lead(state.Deck, slide));
    }

    public Func<Control?> FocusTarget { get; init; } = () => null;

    private void OpenMenu(Slide slide, Action closed)
    {
        if (!state.Slides.Marks(slide, state.Current)) state.Slides.Collapse(slide);
        if (!ReferenceEquals(slide, state.Current)) host.Select(slide);
        contextMenus.Open(MenuRoot, host.View, closed);
    }
}
