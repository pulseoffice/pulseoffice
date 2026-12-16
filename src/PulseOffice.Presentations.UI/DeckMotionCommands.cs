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
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } slide && AnimationTarget(t, slide) is not null,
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

    public AnimationEffect? EffectFor(string? key)
    {
        if (key is null || Context.Target is not { } t || t.CurrentSlide() is not { } slide || AnimationTarget(t, slide) is not { } element) return null;
        var split = key.IndexOf(':', StringComparison.Ordinal);
        if (split <= 0 || !Enum.TryParse<AnimationCategory>(key[..split], out var category)) return null;
        var preset = key[(split + 1)..];
        if (!presets.Presets(category).Contains(preset, StringComparer.Ordinal)) return null;
        return new AnimationEffect
        {
            Id = slide.NextAnimationId(),
            TargetId = element.Id,
            Category = category,
            Preset = preset,
            Trigger = slide.Animations.Count == 0 ? AnimationTrigger.OnClick : AnimationTrigger.AfterPrevious,
        };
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
        if (EffectFor(key) is { } effect)
        {
            t.Actions.AddAnimation(slide, effect);
            t.ShowMotion(DeckMotionPanel.Animations);
        }
        return Task.CompletedTask;
    }

    private SlideElement? AnimationTarget(DeckTarget target, Slide slide) =>
        target.Selected()
        ?? slide.InZOrder().FirstOrDefault(element => element is TextElement)
        ?? slide.InZOrder().FirstOrDefault();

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
