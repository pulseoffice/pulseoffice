using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI;

public interface IDeckSlideStatus
{
    StatusSegment Segment { get; }

    void Update();
}

public sealed class DeckSlideStatus : IDeckSlideStatus
{
    public const string SegmentId = "deck.slide";

    private readonly IActiveDeckContext _context;
    private readonly ITextCatalog _texts;
    private readonly IStatusBarService _status;

    public DeckSlideStatus(IActiveDeckContext context, IStatusBarService status, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(status);
        _status = status;
        _context = context;
        _texts = texts;
        Segment = status.Register(SegmentId, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Presentations);
        NotesToggle = status.Register(NotesToggleId, StatusSegmentKind.Permanent, PulseOffice.Foundation.Modules.ModuleKind.Presentations);
        NotesToggle.CommandId = "deck.view.notesPane";
        context.Changed += (_, _) => Update();
        context.WindowChanged += (_, window) => Write(window);
        texts.LanguageChanged += (_, _) => Update();
        Update();
    }

    public StatusSegment Segment { get; }

    public const string NotesToggleId = "deck.notesToggle";

    public StatusSegment NotesToggle { get; }

    public void Update()
    {
        foreach (var window in _context.Windows) Write(window);
    }

    private void Write(DeckWindowTarget window)
    {
        using var writing = _status.WritingFor(window.Owner is { } owner ? Avalonia.Controls.TopLevel.GetTopLevel(owner) : null);
        if (window.Target is { } editing && editing.ViewMode() is DeckViewMode.Master or DeckViewMode.NotesMaster or DeckViewMode.HandoutMaster)
        {
            Segment.Text = editing.ViewMode() == DeckViewMode.Master
                ? _texts.Format("deck.status.master", editing.EditedMaster().Name)
                : _texts[editing.ViewMode() == DeckViewMode.NotesMaster ? "command.deck.view.notesMaster.title" : "command.deck.view.handoutMaster.title"];
            Segment.AccessibleName = Segment.Text;
            Segment.IsVisible = true;
            NotesToggle.IsVisible = false;
            return;
        }
        if (window.Target is not { } target || target.Deck.Slides.Count == 0 || target.CurrentSlide() is not { } slide)
        {
            Segment.IsVisible = false;
            NotesToggle.IsVisible = false;
            return;
        }
        var position = _texts.Format("deck.status.slide", target.Deck.IndexOf(slide) + 1, target.Deck.Slides.Count);
        var layoutKey = "deck.layout." + char.ToLowerInvariant(slide.Layout.ToString()[0]) + slide.Layout.ToString()[1..];
        var notes = string.IsNullOrWhiteSpace(slide.Notes) ? string.Empty : $" · {_texts["deck.status.notes"]}";
        var layout = target.Deck.MasterOf(slide).Template(slide);
        var layoutName = layout.HasOwnName ? layout.Name : _texts[layoutKey];
        Segment.Text = $"{position} · {layoutName}{notes}";
        Segment.AccessibleName = Segment.Text;
        Segment.IsVisible = true;
        NotesToggle.Text = _texts["deck.status.notesToggle"];
        NotesToggle.Tooltip = _texts["deck.status.notesToggle.tip"];
        NotesToggle.AccessibleName = NotesToggle.Tooltip;
        NotesToggle.IsVisible = true;
    }
}
