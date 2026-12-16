using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Presentations.UI.ObjectFormatting;

public sealed class DeckFormatSource(
    IActiveDeckContext context, IFormatEditRounds rounds, ITextCatalog texts,
    PulseOffice.UI.Controls.Charts.IInlineChartData? charts = null, PulseOffice.Text.Rich.ITextCultures? cultures = null,
    DeckTableFormatServices? tables = null) : IFormatTargetSource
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
                MediaElement => new DeckMediaFormatTarget(target, slide, element.Id, rounds, texts),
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

    public object State => slide.Find(id) ?? (object)id;

    public EmbeddedObject? Content => slide.Find(id) is ObjectElement placed ? placed.Content : null;

    public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
    {
        if (slide.Find(id) is ObjectElement placed)
            Replace(field, placed with { Content = change(placed.Content) }, placed.Content is PulseOffice.Charts.ChartDefinition ? "deck.action.chartEdit" : "deck.action.shapeStyle");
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

public sealed class DeckMediaFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts)
    : DeckFormatTarget(target, slide, id, rounds, texts), IMediaFormatTarget
{
    public MediaPlaybackOptions Media => Element is MediaElement media
        ? new MediaPlaybackOptions(media.AutoPlay, media.Loop, media.Muted, media.Volume, media.TrimStart, media.TrimEnd, media.FadeIn, media.FadeOut)
        : new MediaPlaybackOptions(false, false, false, 1, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);

    public void ChangeMedia(string field, MediaPlaybackOptions options)
    {
        if (Element is MediaElement media)
            Replace(field, media with
            {
                AutoPlay = options.AutoPlay,
                Loop = options.Loop,
                Muted = options.Muted,
                Volume = options.Volume,
                TrimStart = options.TrimStart,
                TrimEnd = options.TrimEnd,
                FadeIn = options.FadeIn,
                FadeOut = options.FadeOut,
            }, "deck.action.mediaOptions");
    }
}
