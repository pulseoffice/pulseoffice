namespace PulseOffice.Presentations;

public interface IGalleryAnimations
{
    IReadOnlyList<AnimationCategory> Categories { get; }

    bool IsGallery(AnimationCategory category);

    IReadOnlyList<AnimationEffect> Apply(IReadOnlyList<AnimationEffect> current, IReadOnlyList<AnimationEffect> chosen);
}

public sealed class GalleryAnimations : IGalleryAnimations
{
    public IReadOnlyList<AnimationCategory> Categories { get; } =
        [AnimationCategory.Entrance, AnimationCategory.Emphasis, AnimationCategory.Exit, AnimationCategory.MotionPath];

    public bool IsGallery(AnimationCategory category) => Categories.Contains(category);

    public IReadOnlyList<AnimationEffect> Apply(IReadOnlyList<AnimationEffect> current, IReadOnlyList<AnimationEffect> chosen)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(chosen);
        var animations = current.ToList();
        var added = new List<AnimationEffect>();
        var lastReplaced = -1;
        foreach (var effect in chosen)
        {
            var existing = animations.FindLastIndex(own => own.TargetId == effect.TargetId && IsGallery(own.Category));
            if (existing < 0)
            {
                added.Add(effect);
                continue;
            }
            animations[existing] = animations[existing] with
            {
                Category = effect.Category,
                Preset = effect.Preset,
                Subtype = null,
                MotionPath = null,
                Native = null,
            };
            lastReplaced = Math.Max(lastReplaced, existing);
        }
        if (lastReplaced < 0) return [.. animations, .. added];
        animations.InsertRange(lastReplaced + 1, added.Select(effect => effect with { Trigger = AnimationTrigger.WithPrevious }));
        return animations;
    }
}
