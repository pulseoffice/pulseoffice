namespace PulseOffice.Presentations;

public interface IAnimationParagraphGrouping
{
    IReadOnlyList<AnimationEffect> ByParagraph(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, int paragraphs);

    IReadOnlyList<AnimationEffect> ByLevel(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, IReadOnlyList<int> levels, int groupLevel);

    int GroupLevel(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, IReadOnlyList<int> levels);

    IReadOnlyList<AnimationEffect> AsOneObject(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect);
}

public sealed class AnimationParagraphGrouping : IAnimationParagraphGrouping
{
    public IReadOnlyList<AnimationEffect> ByParagraph(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, int paragraphs) =>
        ByLevel(effects, effect, [.. Enumerable.Repeat(0, Math.Max(paragraphs, 0))], 1);

    public IReadOnlyList<AnimationEffect> ByLevel(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, IReadOnlyList<int> levels, int groupLevel)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(levels);
        if (effect.Paragraph is not null)
        {
            effects = AsOneObject(effects, effect);
            effect = effects.FirstOrDefault(existing => existing.TargetId == effect.TargetId && existing.Paragraph is null && existing.Preset == effect.Preset && existing.Category == effect.Category) ?? effect;
        }
        var paragraphs = levels.Count;
        var at = IndexOf(effects, effect.Id);
        if (at < 0 || effect.Paragraph is not null || paragraphs < 2) return effects;
        var split = new List<AnimationEffect>(paragraphs) { effect with { Paragraph = 0, Native = null } };
        var taken = effects.Select(existing => existing.Id).ToHashSet(StringComparer.Ordinal);
        for (var paragraph = 1; paragraph < paragraphs; paragraph++)
        {
            var id = $"{effect.Id}.p{paragraph}";
            for (var suffix = 2; !taken.Add(id); suffix++) id = $"{effect.Id}.p{paragraph}.{suffix}";
            var trigger = levels[paragraph] < groupLevel ? AnimationTrigger.OnClick : AnimationTrigger.WithPrevious;
            split.Add(effect with { Id = id, Paragraph = paragraph, Trigger = trigger, DelayMs = 0, TriggerShapeId = null, Native = null });
        }
        return [.. effects.Take(at), .. split, .. effects.Skip(at + 1)];
    }

    public int GroupLevel(IReadOnlyList<AnimationEffect> effects, AnimationEffect effect, IReadOnlyList<int> levels)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(effect);
        ArgumentNullException.ThrowIfNull(levels);
        var steps = effects.Where(other => Sibling(other, effect) && other.Paragraph is > 0 && other.Paragraph < levels.Count)
            .Select(other => (Level: levels[other.Paragraph!.Value], Clicks: other.Trigger == AnimationTrigger.OnClick))
            .ToList();
        for (var level = 0; level <= MaxGroupLevel; level++)
            if (steps.All(step => step.Clicks == step.Level < level)) return level;
        return 1;
    }

    public const int MaxGroupLevel = 5;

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
