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

    public DeckSlideStatus(IActiveDeckContext context, IStatusBarService status, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(status);
        _context = context;
        _texts = texts;
        Segment = status.Register(SegmentId, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Presentations);
        context.Changed += (_, _) => Update();
        texts.LanguageChanged += (_, _) => Update();
        Update();
    }

    public StatusSegment Segment { get; }

    public void Update()
    {
        if (_context.Target is not { } target || target.Deck.Slides.Count == 0 || target.CurrentSlide() is not { } slide)
        {
            Segment.IsVisible = false;
            return;
        }
        var position = _texts.Format("deck.status.slide", target.Deck.IndexOf(slide) + 1, target.Deck.Slides.Count);
        var layoutKey = "deck.layout." + char.ToLowerInvariant(slide.Layout.ToString()[0]) + slide.Layout.ToString()[1..];
        var notes = string.IsNullOrWhiteSpace(slide.Notes) ? string.Empty : $" · {_texts["deck.status.notes"]}";
        Segment.Text = $"{position} · {_texts[layoutKey]}{notes}";
        Segment.AccessibleName = Segment.Text;
        Segment.IsVisible = true;
    }
}
