namespace PulseOffice.Presentations;

public enum MediaStart
{
    WhenClicked,
    InClickSequence,
    WithPrevious,
    AfterPrevious,
}

public readonly record struct MediaStartChoice(MediaStart Start, int DelayMs = 0)
{
    public bool IsAutomatic => Start is MediaStart.WithPrevious or MediaStart.AfterPrevious;
}

public static class MediaPresets
{
    public const string Play = "play";

    public const string TogglePause = "toggle-pause";

    public const string Stop = "stop";
}

public interface IMediaStarts
{
    AnimationEffect? EffectOf(IReadOnlyList<AnimationEffect> effects, string mediaId);

    MediaStartChoice Of(IReadOnlyList<AnimationEffect> effects, string mediaId);

    IReadOnlyList<AnimationEffect> With(Slide slide, string mediaId, MediaStartChoice choice, int? lengthMs = null);
}

public sealed class MediaStarts : IMediaStarts
{
    private const int UnknownLengthMs = 1;

    public AnimationEffect? EffectOf(IReadOnlyList<AnimationEffect> effects, string mediaId)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return effects.FirstOrDefault(effect => Plays(effect, mediaId) && !effect.IsTriggered)
            ?? effects.FirstOrDefault(effect => Plays(effect, mediaId) && TriggeredByItself(effect));
    }

    public MediaStartChoice Of(IReadOnlyList<AnimationEffect> effects, string mediaId) =>
        EffectOf(effects, mediaId) is not { } effect ? new MediaStartChoice(MediaStart.WhenClicked)
            : new MediaStartChoice(effect.IsTriggered ? MediaStart.WhenClicked : effect.Trigger switch
            {
                AnimationTrigger.WithPrevious => MediaStart.WithPrevious,
                AnimationTrigger.AfterPrevious => MediaStart.AfterPrevious,
                _ => MediaStart.InClickSequence,
            }, effect.DelayMs);

    public IReadOnlyList<AnimationEffect> With(Slide slide, string mediaId, MediaStartChoice choice, int? lengthMs = null)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var effects = slide.Animations;
        if (Of(effects, mediaId) == choice) return [.. effects];

        var existing = EffectOf(effects, mediaId);
        if (choice is { Start: MediaStart.WhenClicked, DelayMs: <= 0 })
            return [.. effects.Where(effect => effect.Id != existing?.Id)];

        var chosen = (existing ?? new AnimationEffect
        {
            Id = slide.NextAnimationId(),
            TargetId = mediaId,
            Category = AnimationCategory.Media,
            Preset = MediaPresets.Play,
            DurationMs = Math.Clamp(lengthMs ?? UnknownLengthMs, UnknownLengthMs, AnimationEffect.LongestTimingMs),
        }) with
        {
            Trigger = choice.Start switch
            {
                MediaStart.WithPrevious => AnimationTrigger.WithPrevious,
                MediaStart.AfterPrevious => AnimationTrigger.AfterPrevious,
                _ => AnimationTrigger.OnClick,
            },
            TriggerShapeId = choice.Start == MediaStart.WhenClicked ? mediaId : null,
            DelayMs = Math.Clamp(choice.DelayMs, 0, AnimationEffect.LongestTimingMs),
        };
        if (existing is not null) return [.. effects.Select(effect => effect.Id == existing.Id ? chosen : effect)];

        var list = effects.ToList();
        list.Insert(choice.IsAutomatic ? EndOfEntry(list) : list.Count, chosen);
        return list;
    }

    private int EndOfEntry(List<AnimationEffect> effects)
    {
        var click = effects.FindIndex(effect => !effect.IsTriggered && effect.Trigger == AnimationTrigger.OnClick);
        return click < 0 ? effects.Count : click;
    }

    private bool Plays(AnimationEffect effect, string mediaId) =>
        effect.Category == AnimationCategory.Media
        && string.Equals(effect.Preset, MediaPresets.Play, StringComparison.Ordinal)
        && string.Equals(effect.TargetId, mediaId, StringComparison.Ordinal);

    private bool TriggeredByItself(AnimationEffect effect) => string.Equals(effect.TriggerShapeId, effect.TargetId, StringComparison.Ordinal);
}
