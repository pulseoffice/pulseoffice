using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Zoom;

namespace PulseOffice.Presentations.UI;

public enum DeckViewMode { Normal, Sorter, Outline, Notes, Master, NotesMaster, HandoutMaster }

public enum DeckMotionPanel
{
    Transition,
    Animations,
}

public sealed record SelectedMotionPath(AnimationEffect Effect, PulseOffice.Drawing.Freeform.FreeformPath Shape, Action<PulseOffice.Drawing.Freeform.FreeformPath> Commit, Action Delete);

public sealed record DeckTarget(
    Presentation Deck,
    DeckActions Actions,
    Func<Slide?> CurrentSlide,
    Func<int> CurrentIndex,
    Action Play,
    Action<Func<RichText, (int Start, int End)?, RichText>> ApplyText,
    Func<bool> HasTextTarget,
    Func<SlideElement?> Selected,
    Func<IReadOnlyList<SlideElement>> SelectedMany,
    Action<IReadOnlyList<SlideElement>> Select,
    Action<int> GoToSlide,
    Func<string?> SelectedText,
    Action<DeckViewMode> SetViewMode,
    Func<DeckViewMode> ViewMode,
    Func<int?> LastEditedIndex,
    Func<ViewZoom> Zoom,
    Action<ViewZoom> SetZoom,
    Func<double> EffectiveZoom,
    Func<bool> IsTyping,
    Func<string, bool> TypeAtCaret,
    DeckViewOptions Options,
    Action<ViewZoom> RestoreZoom,
    Func<byte[], string, bool> InsertImageBytes,
    Func<byte[], string, string, bool> InsertLinkedImage,
    Func<TextSelection?> CommitSelection,
    Func<TextElement?> TextTarget,
    Func<(int Start, int End)?> TextRange)
{
    public Func<int?> TextCaret { get; init; } = () => null;

    public Func<string?> LookupWord { get; init; } = () => null;

    public Action SelectLookupWord { get; init; } = () => { };

    public Action<DeckMotionPanel> ShowMotion { get; init; } = _ => { };

    public Action<AnimationEffect?> PreviewAnimation { get; init; } = _ => { };

    public Action<SlideTransition?> PreviewTransition { get; init; } = _ => { };

    public Func<PulseOffice.Foundation.Units.Twip, PulseOffice.Foundation.Units.Twip, PulseOffice.UI.Controls.Review.CommentPlace?> CommentAnchor { get; init; } = (_, _) => null;

    public Func<PulseOffice.Foundation.Units.DocumentPoint?> CommentPoint { get; init; } = () => null;

    public Func<ChosenChrome?> Chrome { get; init; } = () => null;

    public Func<SelectedMotionPath?> MotionPath { get; init; } = () => null;

    public Func<string, PulseOffice.UI.Controls.Formatting.ObjectPlace?> PlaceOf { get; init; } = _ => null;

    public Func<PulseOffice.Foundation.Units.DocumentPoint?> TakeDropAim { get; init; } = () => null;

    public Func<IReadOnlyList<Slide>> SelectedSlides { get; init; } = () => [];

    public Func<bool> SlidePaneFocused { get; init; } = () => false;

    public Func<Slide?> OnionSkinSlide { get; init; } = () => null;

    public Action<int, int> SelectNotes { get; init; } = (_, _) => { };

    public Func<PulseOffice.UI.Controls.Shapes.ObjectNudge, bool> NudgeObjects { get; init; } = _ => false;

    public bool CopiesSlides() => ViewMode() == DeckViewMode.Sorter || (ViewMode() == DeckViewMode.Normal && SlidePaneFocused() && SelectedMany().Count == 0);

    public IReadOnlyList<Slide> SlidesToCopy() =>
        SelectedSlides() is { Count: > 0 } chosen ? chosen : CurrentSlide() is { } current ? [current] : [];

    public Func<string?> MasterLayoutId { get; init; } = () => null;

    public Func<IDeckMasterSurface?> MasterSurface { get; init; } = () => null;

    public Func<string?> EditedMasterId { get; init; } = () => null;

    public SlideMaster EditedMaster() => Deck.MasterById(EditedMasterId());

    public Action<string?> SelectMasterLayout { get; init; } = _ => { };

    public ZoomSubject ZoomSubject => new(Zoom, EffectiveZoom, SetZoom, ZoomLimits.Slides)
    {
        PageAspect = Deck.Size.Width.Value > 0 ? (double)Deck.Size.Height.Value / Deck.Size.Width.Value : 0.5625,
        Slides = true,
    };

    public Action<string> EditText { get; init; } = _ => { };

    public Func<bool> EditTableCell { get; init; } = () => false;

    public Func<IReadOnlyList<TextParagraph>, string?, bool> InsertParagraphsAtCaret { get; init; } = (_, _) => false;

    public Func<RichText?> ShapeText { get; init; } = () => null;

    public Func<(int Start, int End)?> ShapeRange { get; init; } = () => null;

    public Func<(RichText Text, int Start, int End)?> TextProbe { get; init; } = () => null;

    public string? ThemeFont()
    {
        if (CurrentSlide() is not { } slide) return null;
        var fonts = Deck.ThemeOf(slide).Fonts;
        if (ReadText() is not { } text) return fonts.Minor;
        var major = text.Paragraphs.Count > 0
            ? text.Paragraphs.All(paragraph => paragraph.MajorFont)
            : text.Role is PlaceholderRole.Title;
        return major ? fonts.Major : fonts.Minor;
    }

    public RichText? ReadText() => ShapeText() ?? TextProbe()?.Text ?? TextTarget()?.Text;

    public (int Start, int End)? ReadRange() =>
        ShapeText() is not null ? ShapeRange()
        : TextProbe() is { } probe ? (probe.Start, probe.End)
        : TextRange() ?? (TextCaret() is { } caret ? (caret, caret) : null);
}

public sealed record TextSelection(string ElementId, int Start, int End);

public interface IActiveDeckContext
{
    DeckTarget? Target { get; }

    Avalonia.Controls.Control? Owner => null;

    bool HasDeck { get; }

    void Attach(DeckTarget target);

    void Detach(DeckTarget target);

    void Reannounce(DeckTarget target);

    void Attach(Avalonia.Controls.Control owner, DeckTarget target) => Attach(target);

    event EventHandler? Changed;

    IReadOnlyList<DeckWindowTarget> Windows => [new(Owner, Target)];

    event EventHandler<DeckWindowTarget>? WindowChanged
    {
        add { }
        remove { }
    }
}

public sealed record DeckWindowTarget(Avalonia.Controls.Control? Owner, DeckTarget? Target);

public sealed class ActiveDeckContext : IActiveDeckContext
{
    private DeckTarget? _target;

    public DeckTarget? Target => _target;

    public bool HasDeck => _target is not null;

    public event EventHandler? Changed;

    public void Attach(DeckTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _target = target;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Reannounce(DeckTarget target)
    {
        if (ReferenceEquals(_target, target)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Detach(DeckTarget target)
    {
        if (!ReferenceEquals(_target, target)) return;
        _target = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
