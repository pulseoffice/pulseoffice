using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckMotionCommands(
    IActiveDeckContext context,
    ITransitionCatalog transitions,
    IAnimationPresetRegistry presets,
    Motion.IAnimationLooks looks,
    ITextCatalog texts) : DeckCommandSet(context)
{
    private static readonly AnimationCategory[] GalleryCategories =
        [AnimationCategory.Entrance, AnimationCategory.Emphasis, AnimationCategory.Exit, AnimationCategory.MotionPath];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("deck.transition.dialog", DeckMotionPanel.Transition),
        Command("deck.animation.dialog", DeckMotionPanel.Animations),
        Prototype("deck.transition.gallery") with
        {
            Surface = CommandSurface.Ribbon | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            RibbonControl = new ChoiceSpec(TransitionChoices, CurrentTransition)
            {
                Look = RibbonChoiceLook.Band,
                Band = new RibbonBandSpec(1, 7, 16.0 / 9.0) { PopoverTileWidth = 112, PopoverColumns = 6 },
                MoreCommandId = "deck.transition.dialog",
                Hover = PreviewTransition,
            },
            Execute = (ctx, _) => ApplyTransition(ctx.Argument as string),
        },
        Prototype("deck.anim.gallery") with
        {
            Surface = CommandSurface.Ribbon | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } slide && AnimationTargets(t, slide).Count > 0,
            RibbonControl = new ChoiceSpec(AnimationChoices, CurrentAnimation)
            {
                Look = RibbonChoiceLook.Band,
                Band = new RibbonBandSpec(1, 8, 1.4) { PopoverTileWidth = 84, PopoverColumns = 8 },
                MoreCommandId = "deck.animation.dialog",
                Hover = PreviewAnimation,
            },
            Execute = (ctx, _) => ApplyAnimation(ctx.Argument as string),
        },
    ];

    public IReadOnlyList<RibbonChoice> AnimationChoices() =>
    [
        .. GalleryCategories.SelectMany(category => presets.Presets(category).Select(preset =>
            new RibbonChoice(Key(category, preset), looks.PresetName(preset))
            {
                Thumbnail = new Motion.AnimationRibbonThumbnail(new Motion.AnimationPresetChoice(category, preset)),
                Section = looks.CategoryName(category),
            })),
    ];

    public AnimationEffect? EffectFor(string? key) => EffectsFor(key) is [var first, ..] ? first : null;

    public IReadOnlyList<AnimationEffect> EffectsFor(string? key)
    {
        if (key is null || Context.Target is not { } t || t.CurrentSlide() is not { } slide) return [];
        var targets = AnimationTargets(t, slide);
        if (targets.Count == 0) return [];
        var split = key.IndexOf(':', StringComparison.Ordinal);
        if (split <= 0 || !Enum.TryParse<AnimationCategory>(key[..split], out var category)) return [];
        var preset = key[(split + 1)..];
        if (!presets.Presets(category).Contains(preset, StringComparer.Ordinal)) return [];
        var firstId = slide.NextAnimationId();
        return [.. targets.Select((element, index) => new AnimationEffect
        {
            Id = index == 0 ? firstId : $"{firstId}-{index}",
            TargetId = element.Id,
            Category = category,
            Preset = preset,
            Trigger = index > 0 ? AnimationTrigger.WithPrevious
                : slide.Animations.Count == 0 ? AnimationTrigger.OnClick : AnimationTrigger.AfterPrevious,
        })];
    }

    private string Key(AnimationCategory category, string preset) => $"{category}:{preset}";

    private string? CurrentAnimation()
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide || t.Selected() is not { } element) return null;
        return slide.Animations.LastOrDefault(effect => effect.TargetId == element.Id && GalleryCategories.Contains(effect.Category)) is { } last
            ? Key(last.Category, last.Preset)
            : null;
    }

    private void PreviewAnimation(string? key)
    {
        if (Context.Target is not { } t) return;
        t.PreviewAnimation(EffectFor(key));
    }

    private Task ApplyAnimation(string? key)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return Task.CompletedTask;
        t.PreviewAnimation(null);
        if (key is null)
        {
            t.ShowMotion(DeckMotionPanel.Animations);
            return Task.CompletedTask;
        }
        var effects = EffectsFor(key);
        if (effects.Count == 0) return Task.CompletedTask;
        var animations = slide.Animations.ToList();
        var added = new List<AnimationEffect>();
        foreach (var effect in effects)
        {
            var existing = animations.FindLastIndex(own => own.TargetId == effect.TargetId && GalleryCategories.Contains(own.Category));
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
        }
        if (added.Count == 1 && animations.SequenceEqual(slide.Animations))
            t.Actions.AddAnimation(slide, added[0]);
        else
            t.Actions.ReplaceAnimations(slide, [.. animations, .. added]);
        t.ShowMotion(DeckMotionPanel.Animations);
        return Task.CompletedTask;
    }

    private IReadOnlyList<SlideElement> AnimationTargets(DeckTarget target, Slide slide)
    {
        var selected = target.SelectedMany().Where(element => slide.Find(element.Id) is not null).OrderBy(element => element.ZOrder).ToList();
        if (selected.Count > 0) return selected;
        return (target.Selected() ?? slide.InZOrder().FirstOrDefault(element => element is TextElement) ?? slide.InZOrder().FirstOrDefault()) is { } single ? [single] : [];
    }

    private IReadOnlyList<RibbonChoice> TransitionChoices()
    {
        var template = Context.Target?.CurrentSlide()?.Transition ?? SlideTransition.None;
        return [.. transitions.Entries.Select(entry => new RibbonChoice(entry.Kind.ToString(), texts[$"deck.transition.{char.ToLowerInvariant(entry.Kind.ToString()[0])}{entry.Kind.ToString()[1..]}"])
        {
            Thumbnail = new Motion.TransitionRibbonThumbnail(transitions.Choose(template, entry.Kind)),
            Section = texts[$"deck.motion.group.{entry.Group switch { TransitionGroup.Exciting => "exciting", TransitionGroup.Dynamic => "dynamic", _ => "subtle" }}"],
        })];
    }

    private string? CurrentTransition() => Context.Target?.CurrentSlide()?.Transition.Kind.ToString();

    private Task ApplyTransition(string? key)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return Task.CompletedTask;
        if (key is null) t.ShowMotion(DeckMotionPanel.Transition);
        else if (Enum.TryParse<TransitionKind>(key, out var kind))
        {
            var chosen = transitions.Choose(slide.Transition, kind);
            t.PreviewTransition(null);
            t.Actions.SetTransition(slide, chosen);
            t.PreviewTransition(chosen);
        }
        return Task.CompletedTask;
    }

    public SlideTransition? TransitionFor(string? key) =>
        key is not null && Context.Target?.CurrentSlide() is { } slide && Enum.TryParse<TransitionKind>(key, out var kind)
            ? transitions.Choose(slide.Transition, kind)
            : null;

    private void PreviewTransition(string? key) => Context.Target?.PreviewTransition(TransitionFor(key));

    private CommandDefinition Command(string id, DeckMotionPanel panel) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, _) =>
            {
                Context.Target?.ShowMotion(panel);
                return Task.CompletedTask;
            },
        };
}
