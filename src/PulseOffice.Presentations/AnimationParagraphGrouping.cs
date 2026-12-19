namespace PulseOffice.Presentations;

public interface IAnimationParagraphGrouping
{
    IReadOnlyList<AnimationEffect> ByParagraph(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, int paragraphs);

    IReadOnlyList<AnimationEffect> AsOneObject(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect);
}

public sealed class AnimationParagraphGrouping : IAnimationParagraphGrouping
{
    public IReadOnlyList<AnimationEffect> ByParagraph(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, int paragraphs)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(effect);
        var at = IndexOf(effects, effect.Id);
        if (at < 0 || effect.Paragraph is not null || paragraphs < 2) return effects;
        var split = new List<AnimationEffect>(paragraphs) { effect with { Paragraph = 0, Native = null } };
        var taken = effects.Select(existing => existing.Id).ToHashSet(StringComparer.Ordinal);
        for (var paragraph = 1; paragraph < paragraphs; paragraph++)
        {
            var id = $"{effect.Id}.p{paragraph}";
            for (var suffix = 2; !taken.Add(id); suffix++) id = $"{effect.Id}.p{paragraph}.{suffix}";
            split.Add(effect with { Id = id, Paragraph = paragraph, Trigger = AnimationTrigger.OnClick, DelayMs = 0, TriggerShapeId = null, Native = null });
        }
        return [.. effects.Take(at), .. split, .. effects.Skip(at + 1)];
    }

    public IReadOnlyList<AnimationEffect> AsOneObject(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(effect);
        if (effect.Paragraph is null) return effects;
        var siblings = effects.Where(other => Sibling(other, effect)).ToList();
        if (siblings.Count == 0) return effects;
        var first = siblings[0];
        var merged = first with { Paragraph = null, Native = null };
        var result = new List<AnimationEffect>(effects.Count);
        foreach (var existing in effects)
        {
            if (ReferenceEquals(existing, first)) result.Add(merged);
            else if (!siblings.Contains(existing)) result.Add(existing);
        }
        return result;
    }

    private static bool Sibling(AnimationEffect candidate, AnimationEffect effect) =>
        candidate.Paragraph is not null && candidate.TargetId == effect.TargetId
        && candidate.Category == effect.Category && candidate.Preset == effect.Preset;

    private static int IndexOf(IReadOnlyList<AnimationEffect> effects, string id)
    {
        for (var index = 0; index < effects.Count; index++)
            if (effects[index].Id == id) return index;
        return -1;
    }
}
