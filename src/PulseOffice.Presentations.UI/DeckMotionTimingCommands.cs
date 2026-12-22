using PulseOffice.Foundation.Modules;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckMotionTimingCommands(IActiveDeckContext context, Motion.IAnimationLooks looks) : DeckCommandSet(context)
{
    private readonly IReadOnlyList<double> _seconds = [0.25, 0.5, 0.75, 1, 1.5, 2, 3, 5];

    private const double LongestSeconds = 600;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("deck.anim.start", t => Effects(t).Count > 0) with
        {
            RibbonControl = new ChoiceSpec(StartChoices, () => Effects(Context.Target)?.FirstOrDefault()?.Trigger.ToString()) { Width = 150 },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is string key && Enum.TryParse<AnimationTrigger>(key, out var trigger)) EditEffects(effect => effect with { Trigger = trigger });
                return Task.CompletedTask;
            },
        },
        Editing("deck.anim.duration", t => Effects(t).Count > 0) with
        {
            RibbonControl = new NumberBoxSpec(() => Effects(Context.Target)?.FirstOrDefault()?.DurationMs / 1000.0, _seconds, 0.05, LongestSeconds) { Suffix = " s" },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is double seconds) EditEffects(effect => effect with { DurationMs = Milliseconds(seconds) });
                return Task.CompletedTask;
            },
        },
        Editing("deck.anim.delay", t => Effects(t).Count > 0) with
        {
            RibbonControl = new NumberBoxSpec(() => Effects(Context.Target)?.FirstOrDefault()?.DelayMs / 1000.0, _seconds, 0, LongestSeconds) { Suffix = " s" },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is double seconds) EditEffects(effect => effect with { DelayMs = Milliseconds(seconds) });
                return Task.CompletedTask;
            },
        },
        Editing("deck.transition.duration", t => t.CurrentSlide() is { Transition.IsNone: false }) with
        {
            RibbonControl = new NumberBoxSpec(() => Context.Target?.CurrentSlide() is { Transition.IsNone: false } slide ? slide.Transition.DurationMs / 1000.0 : null, _seconds, 0.05, 60) { Suffix = " s" },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is double seconds && Context.Target is { } t && t.CurrentSlide() is { } slide)
                    t.Actions.SetTransition(slide, slide.Transition with { DurationMs = Milliseconds(seconds) });
                return Task.CompletedTask;
            },
        },
        Editing("deck.transition.applyAll", t => t.CurrentSlide() is not null && t.Deck.Slides.Count > 1) with
        {
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide)
                    t.Actions.SetTransitions([.. t.Deck.Slides], slide.Transition);
                return Task.CompletedTask;
            },
        },
    ];

    private CommandDefinition Editing(string id, Func<DeckTarget, bool> enabled) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Ribbon | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && enabled(t),
        };

    private IReadOnlyList<RibbonChoice> StartChoices() =>
        [.. Enum.GetValues<AnimationTrigger>().Select(trigger => new RibbonChoice(trigger.ToString(), looks.TriggerName(trigger)))];

    private IReadOnlyList<AnimationEffect> Effects(DeckTarget? target) =>
        target?.CurrentSlide() is { } slide && target.Selected() is { } element
            ? [.. slide.Animations.Where(effect => effect.TargetId == element.Id)]
            : [];

    private void EditEffects(Func<AnimationEffect, AnimationEffect> change)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide || t.Selected() is not { } element) return;
        if (!slide.Animations.Any(effect => effect.TargetId == element.Id)) return;
        t.Actions.ReplaceAnimations(slide, [.. slide.Animations.Select(effect => effect.TargetId == element.Id ? change(effect) : effect)]);
    }

    private int Milliseconds(double seconds) =>
        (int)Math.Round(Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, LongestSeconds) * 1000);
}
