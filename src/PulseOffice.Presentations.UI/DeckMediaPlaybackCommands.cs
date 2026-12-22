using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckMediaPlaybackCommands(IActiveDeckContext context, IDeckMediaStarts starts) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Start("deck.media.start.whenClicked", MediaStart.WhenClicked),
        Start("deck.media.start.inClickSequence", MediaStart.InClickSequence),
        Start("deck.media.start.withPrevious", MediaStart.WithPrevious),
        Start("deck.media.start.afterPrevious", MediaStart.AfterPrevious),
        Toggle("deck.media.acrossSlides", media => media.StopAfterSlides > 1, (media, on) => media with { StopAfterSlides = on ? MediaElement.EverySlide : 1 }),
        Toggle("deck.media.loop", media => media.Loop, (media, on) => media with { Loop = on }),
        Toggle("deck.media.hideWhenStopped", media => media.HideWhenStopped, (media, on) => media with { HideWhenStopped = on }),
        Toggle("deck.media.rewind", media => media.RewindWhenFinished, (media, on) => media with { RewindWhenFinished = on }),
        Toggle("deck.media.fullScreen", media => media.FullScreen, (media, on) => media with { FullScreen = on }, media => media.Kind == MediaKind.Video),
        Toggle("deck.media.mute", media => media.Muted, (media, on) => media with { Muted = on }),
        Volume("deck.media.volume.low", LowVolume),
        Volume("deck.media.volume.medium", MediumVolume),
        Volume("deck.media.volume.high", HighVolume),
    ];

    private const double LowVolume = 0.25;
    private const double MediumVolume = 0.5;
    private const double HighVolume = 1;

    private CommandDefinition Volume(string id, double level) =>
        Editing(id, _ => true) with
        {
            IsChoice = true,
            CheckedWhen = _ => Selected() is { } selected && !selected.Media.Muted && Math.Abs(selected.Media.Volume - level) < 0.01,
            Execute = (_, _) =>
            {
                if (Selected() is { } selected)
                    selected.Target.Actions.ReplaceElement(selected.Slide, selected.Media with { Volume = level, Muted = false }, "deck.action.mediaOptions");
                return Task.CompletedTask;
            },
        };

    private CommandDefinition Start(string id, MediaStart start) =>
        Editing(id, _ => true) with
        {
            IsChoice = true,
            CheckedWhen = _ => Selected() is { } selected && starts.Of(selected.Slide, selected.Media.Id).Start == start,
            Execute = (_, _) => Selected() is { } selected
                ? starts.ChooseAsync(selected.Target, selected.Slide, selected.Media.Id, starts.Of(selected.Slide, selected.Media.Id) with { Start = start })
                : Task.CompletedTask,
        };

    private CommandDefinition Toggle(string id, Func<MediaElement, bool> current, Func<MediaElement, bool, MediaElement> change, Func<MediaElement, bool>? applies = null) =>
        Editing(id, applies ?? (_ => true)) with
        {
            CheckedWhen = _ => Selected() is { } selected && current(selected.Media),
            Execute = (_, _) =>
            {
                if (Selected() is { } selected)
                    selected.Target.Actions.ReplaceElement(selected.Slide, change(selected.Media, !current(selected.Media)), "deck.action.mediaOptions");
                return Task.CompletedTask;
            },
        };

    private CommandDefinition Editing(string id, Func<MediaElement, bool> applies) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Selected() is { } selected && applies(selected.Media),
        };

    private (DeckTarget Target, Slide Slide, MediaElement Media)? Selected() =>
        Context.Target is { } target && target.CurrentSlide() is { } slide && target.Selected() is MediaElement media ? (target, slide, media) : null;
}
