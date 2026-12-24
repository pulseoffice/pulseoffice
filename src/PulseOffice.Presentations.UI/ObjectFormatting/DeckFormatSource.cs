using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Presentations.UI.ObjectFormatting;

public sealed class DeckFormatSource(
    IActiveDeckContext context, IFormatEditRounds rounds, ITextCatalog texts,
    PulseOffice.UI.Controls.Charts.IInlineChartData? charts = null, PulseOffice.Text.Rich.ITextCultures? cultures = null,
    DeckTableFormatServices? tables = null, IDeckMediaStarts? mediaStarts = null) : IFormatTargetSource
{
    public IFormatTarget? Current =>
        context.Target is { } target && target.CurrentSlide() is { } slide && target.Selected() is { } element
            ? element switch
            {
                ObjectElement { Content: PulseOffice.Document.Embedding.DataTableObject } when tables is not null => new DeckTableFormatTarget(target, slide, element.Id, rounds, texts, tables),
                ObjectElement => new DeckObjectFormatTarget(target, slide, element.Id, rounds, texts)
                {
                    Charts = charts is not null && cultures is not null ? charts.Source(cultures.For(target.Deck.TextLanguage)) : null,
                },
                TextElement => new DeckTextFormatTarget(target, slide, element.Id, rounds, texts),
                MediaElement => new DeckMediaFormatTarget(target, slide, element.Id, rounds, texts, mediaStarts),
                _ => new DeckFormatTarget(target, slide, element.Id, rounds, texts),
            }
            : null;
}

public class DeckFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts) : IFramedFormatTarget
{
    public string Identity => $"deck:{id}";

    protected DeckTarget Deck => target;

    protected string Id => id;

    protected IFormatEditRounds Rounds => rounds;

    protected ITextCatalog Texts => texts;

    protected ObjectPlace? OnScreen() => target.PlaceOf(id);

    protected SlideElement Element => slide.Find(id) ?? throw new InvalidOperationException($"Element {id} is no longer on its slide.");

    private bool Present => target.Deck.IndexOf(slide) >= 0 && slide.Find(id) is not null;

    public virtual object State => slide.Find(id) ?? (object)id;

    public virtual EmbeddedObject? Content => slide.Find(id) is ObjectElement placed ? placed.Content : null;

    public virtual void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
    {
        if (slide.Find(id) is not ObjectElement placed) return;
        var label = placed.Content is PulseOffice.Charts.ChartDefinition ? "deck.action.chartEdit" : "deck.action.shapeStyle";
        var updated = Companions(field, placed)
            .Select(element => element with { Content = change(element.Content) })
            .Where(element => element != slide.Find(element.Id))
            .Cast<SlideElement>()
            .ToList();
        if (!Present || updated.Count == 0) return;
        using (target.Actions.History.BeginTransaction(texts[label], rounds.Key(Identity, field)))
            if (updated.Count == 1) target.Actions.ReplaceElement(slide, updated[0], label);
            else target.Actions.ReplaceElements(slide, updated, label);
    }

    private IEnumerable<ObjectElement> Companions(string field, ObjectElement placed)
    {
        yield return placed;
        if (field.StartsWith("chart", StringComparison.Ordinal) || field == "crop") yield break;
        foreach (var other in target.SelectedMany().OfType<ObjectElement>())
            if (other.Id != placed.Id && slide.Find(other.Id) is ObjectElement live && live.Content.GetType() == placed.Content.GetType())
                yield return live;
    }

    public ObjectFrame Frame
    {
        get
        {
            var element = Element;
            var bounds = element.Bounds;
            return new ObjectFrame(bounds.Left.ToCentimeters(), bounds.Top.ToCentimeters(), bounds.Width.ToCentimeters(), bounds.Height.ToCentimeters(),
                element is ObjectElement { Content.LocksAspectRatio: true } or MediaElement, element.RotationDegrees);
        }
    }

    public ObjectFrameLimits Limits
    {
        get
        {
            var limit = Math.Max(target.Deck.Size.Width.ToCentimeters(), target.Deck.Size.Height.ToCentimeters()) * 3;
            return new ObjectFrameLimits("deck.position.x", "deck.position.y", -limit, limit, limit);
        }
    }

    public void ChangeFrame(string field, ObjectFrame frame)
    {
        if (!Present) return;
        var element = Element;
        var locked = element is ObjectElement placed ? placed with { Content = placed.Content.WithAspectLock(frame.LockAspect) } : element;
        Replace(field, locked with
        {
            Bounds = new DocumentRect(Twip.FromCentimeters(frame.X), Twip.FromCentimeters(frame.Y), Twip.FromCentimeters(Math.Max(0.05, frame.Width)), Twip.FromCentimeters(Math.Max(0.05, frame.Height))),
            RotationDegrees = frame.Rotation ?? element.RotationDegrees,
        }, "deck.action.transform");
    }

    protected void Replace(string field, SlideElement updated, string labelKey)
    {
        if (!Present || updated == slide.Find(id)) return;
        using (target.Actions.History.BeginTransaction(texts[labelKey], rounds.Key(Identity, field)))
            target.Actions.ReplaceElement(slide, updated, labelKey);
    }
}

public class DeckObjectFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts)
    : DeckFormatTarget(target, slide, id, rounds, texts), ILabelledFormatTarget, IPlacedOnScreenFormatTarget, IChartFormatTarget
{
    public ObjectPlace? Place => OnScreen();

    public PulseOffice.UI.Controls.Charts.ChartEditSource? Charts { get; init; }

    public PulseOffice.UI.Controls.Charts.ChartEditSource? ChartSource => Content is PulseOffice.Charts.ChartDefinition ? Charts : null;

    public bool HasName => false;

    public ObjectLabels Labels => Element is ObjectElement placed ? new ObjectLabels(null, placed.Content.Title, placed.Content.Description) : new ObjectLabels(null, null, null);

    public void ChangeLabels(string field, ObjectLabels labels)
    {
        if (Element is ObjectElement placed)
            Replace(field, placed with { Content = placed.Content with { Title = labels.Title, Description = labels.Description } }, "deck.action.altText");
    }
}

public sealed class DeckMediaFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts, IDeckMediaStarts? starts = null)
    : DeckFormatTarget(target, slide, id, rounds, texts), IMediaFormatTarget
{
    private readonly IReadOnlyList<string> _startKeys = starts is null ? []
        : ["deck.media.start.whenClicked", "deck.media.start.inClickSequence", "deck.media.start.withPrevious", "deck.media.start.afterPrevious"];

    private readonly Slide _slide = slide;

    private MediaStartChoice Chosen => starts?.Of(_slide, Id) ?? default;

    public override object State => (base.State, Chosen);

    public MediaPlaybackOptions Media => Element is MediaElement media
        ? new MediaPlaybackOptions
        {
            StartKeys = _startKeys,
            Start = (int)Chosen.Start,
            Delay = TimeSpan.FromMilliseconds(Chosen.DelayMs),
            ShowsPicture = media.Kind == MediaKind.Video,
            StopAfterSlides = media.StopAfterSlides,
            Loop = media.Loop,
            HideWhenStopped = media.HideWhenStopped,
            RewindWhenFinished = media.RewindWhenFinished,
            FullScreen = media.FullScreen,
            Muted = media.Muted,
            Volume = media.Volume,
            TrimStart = media.TrimStart,
            TrimEnd = media.TrimEnd,
            FadeIn = media.FadeIn,
            FadeOut = media.FadeOut,
        }
        : new MediaPlaybackOptions();

    public void ChangeMedia(string field, MediaPlaybackOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (Element is not MediaElement media) return;
        var choice = new MediaStartChoice((MediaStart)options.Start, (int)options.Delay.TotalMilliseconds);
        if (choice != Chosen)
        {
            _ = starts?.ChooseAsync(Deck, _slide, Id, choice, Rounds.Key(Identity, field));
            return;
        }

        Replace(field, media with
        {
            StopAfterSlides = Math.Clamp(options.StopAfterSlides, 1, MediaElement.EverySlide),
            Loop = options.Loop,
            HideWhenStopped = options.HideWhenStopped,
            RewindWhenFinished = options.RewindWhenFinished,
            FullScreen = options.FullScreen,
            Muted = options.Muted,
            Volume = options.Volume,
            TrimStart = options.TrimStart,
            TrimEnd = options.TrimEnd,
            FadeIn = options.FadeIn,
            FadeOut = options.FadeOut,
        }, "deck.action.mediaOptions");
    }
}
