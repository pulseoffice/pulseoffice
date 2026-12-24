namespace PulseOffice.Presentations;

public interface IAnimationPainting
{
    IReadOnlyList<AnimationEffect> Sample(Slide slide, string sourceId);

    IReadOnlyList<AnimationEffect> Painted(Slide slide, IReadOnlyList<AnimationEffect> sample, string targetId);
}

public sealed class AnimationPainting : IAnimationPainting
{
    public IReadOnlyList<AnimationEffect> Sample(Slide slide, string sourceId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return [.. slide.Animations.Where(effect => effect.TargetId == sourceId && effect.Category != AnimationCategory.Media)];
    }

    public IReadOnlyList<AnimationEffect> Painted(Slide slide, IReadOnlyList<AnimationEffect> sample, string targetId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(sample);
        var kept = slide.Animations.Where(effect => effect.TargetId != targetId || effect.Category == AnimationCategory.Media).ToList();
        var taken = slide.Animations.Select(effect => effect.Id).ToHashSet(StringComparer.Ordinal);
        var number = slide.Animations.Count;
        string FreeId()
        {
            string candidate;
            do candidate = $"{slide.Id}.anim{++number}";
            while (!taken.Add(candidate));
            return candidate;
        }
        var whole = sample.Where(effect => effect.Paragraph is null).Concat(sample.Where(effect => effect.Paragraph is not null).Take(1));
        var copies = whole.Select(effect => effect with
        {
            Id = FreeId(),
            TargetId = targetId,
            Paragraph = null,
            Native = null,
            TriggerShapeId = effect.TriggerShapeId is { } trigger && trigger != targetId && slide.Find(trigger) is not null ? trigger : null,
        }).ToList();
        return [.. kept, .. copies];
    }
}
