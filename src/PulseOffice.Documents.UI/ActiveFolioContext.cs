using PulseOffice.Foundation.Zoom;
using PulseOffice.Documents.UI.Canvas;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Zoom;

namespace PulseOffice.Documents.UI;

public sealed record FolioTarget(
    FolioEditor Editor,
    Func<ViewZoom> Zoom,
    Action<ViewZoom> SetZoom,
    Func<double> EffectiveZoom,
    Func<Task> CopyAsync,
    Func<Task> CutAsync,
    Func<Task> PasteAsync)
{
    public ZoomSubject ZoomSubject => new(Zoom, EffectiveZoom, SetZoom, ZoomLimits.Pages);

    public Func<PulseOffice.UI.Controls.Shapes.ObjectNudge, bool> NudgeObject { get; init; } = _ => false;

    public Func<PulseOffice.UI.Controls.Review.CommentPlace?> CommentAnchor { get; init; } = () => null;

    public Func<string, PulseOffice.UI.Controls.Formatting.ObjectPlace?> PlaceOf { get; init; } = _ => null;

    public Func<PulseOffice.UI.Controls.Formatting.ObjectPlace?> CaretPlace { get; init; } = () => null;

    public Action FocusDocument { get; init; } = () => { };
}

public interface IActiveFolioContext
{
    FolioTarget? Target { get; }

    Avalonia.Controls.Control? Owner => null;

    void Attach(FolioTarget target);

    void Detach(FolioTarget target);

    void Attach(Avalonia.Controls.Control owner, FolioTarget target) => Attach(target);

    event EventHandler? Changed;

    IReadOnlyList<FolioWindowTarget> Windows => [new(Owner, Target)];

    event EventHandler<FolioWindowTarget>? WindowChanged
    {
        add { }
        remove { }
    }
}

public sealed record FolioWindowTarget(Avalonia.Controls.Control? Owner, FolioTarget? Target);

public sealed class ActiveFolioContext : IActiveFolioContext
{
    public FolioTarget? Target { get; private set; }

    public event EventHandler? Changed;

    public void Attach(FolioTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        Target = target;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Detach(FolioTarget target)
    {
        if (!ReferenceEquals(Target, target)) return;
        Target = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
