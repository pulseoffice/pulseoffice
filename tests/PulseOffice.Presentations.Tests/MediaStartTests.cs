using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class MediaStartTests
{
    private readonly IMediaStarts _starts = new MediaStarts();
    private readonly IAnimationScheduler _scheduler = new AnimationScheduler();

    private MediaElement Media(string id) => new()
    {
        Id = id,
        Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(1), Twip.FromCentimeters(1)),
        Kind = MediaKind.Video,
        Data = [0],
        MimeType = "video/mp4",
    };

    private AnimationEffect Fade(string id, AnimationTrigger trigger) => new() { Id = id, TargetId = "text", Trigger = trigger };

    private Slide Slide(params AnimationEffect[] effects)
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.Add(Media("film"));
        foreach (var effect in effects) slide.AddAnimation(effect);
        return slide;
    }

    private Slide With(Slide slide, MediaStart start, int delay = 0, int? length = null)
    {
        var effects = _starts.With(slide, "film", new MediaStartChoice(start, delay), length);
        return Slide([.. effects]);
    }

    [Fact]
    public void A_medium_without_a_play_effect_starts_when_clicked() =>
        Assert.Equal(new MediaStartChoice(MediaStart.WhenClicked), _starts.Of(Slide().Animations, "film"));

    [Fact]
    public void An_automatic_start_joins_the_effects_that_start_with_the_slide()
    {
        var slide = With(Slide(Fade("a", AnimationTrigger.AfterPrevious), Fade("b", AnimationTrigger.OnClick)), MediaStart.WithPrevious, 300, 4000);

        Assert.Equal(["a", "s.anim3", "b"], slide.Animations.Select(effect => effect.Id));
        Assert.Equal(new MediaStartChoice(MediaStart.WithPrevious, 300), _starts.Of(slide.Animations, "film"));
        Assert.Equal(4000, slide.Animations[1].DurationMs);
    }

    [Fact]
    public void A_click_start_goes_last_and_a_change_keeps_its_place()
    {
        var clicked = With(Slide(Fade("a", AnimationTrigger.OnClick)), MediaStart.InClickSequence, 0, 900);
        var after = With(clicked, MediaStart.AfterPrevious);

        Assert.Equal(MediaPresets.Play, after.Animations[1].Preset);
        Assert.Equal((AnimationTrigger.AfterPrevious, 900), (after.Animations[1].Trigger, after.Animations[1].DurationMs));
        Assert.Equal(["a"], With(after, MediaStart.WhenClicked).Animations.Select(effect => effect.Id));
    }

    [Fact]
    public void A_delayed_click_on_the_object_is_a_play_it_triggers_itself()
    {
        var slide = With(Slide(), MediaStart.WhenClicked, 700);

        Assert.Equal("film", Assert.Single(slide.Animations).TriggerShapeId);
        Assert.Equal(new MediaStartChoice(MediaStart.WhenClicked, 700), _starts.Of(slide.Animations, "film"));
        Assert.Empty(With(slide, MediaStart.WhenClicked).Animations);
    }

    [Fact]
    public void A_long_medium_delays_what_follows_it_but_never_holds_the_step_open()
    {
        var alone = With(Slide(), MediaStart.AfterPrevious, 0, 60_000);
        Assert.Equal((0, 1), _scheduler.EntryGroup(_scheduler.Schedule(alone)));

        var followed = Slide([.. alone.Animations, Fade("a", AnimationTrigger.AfterPrevious)]);
        Assert.Equal((0, 60_500), _scheduler.EntryGroup(_scheduler.Schedule(followed)));

        var pictures = _scheduler.ForPictures();
        Assert.Equal(501, pictures.Duration(pictures.Schedule(followed)));
    }

    [Fact]
    public void The_cues_of_a_step_come_due_in_order_and_only_once()
    {
        var slide = With(Slide(), MediaStart.WithPrevious, 400, 2000);
        slide.AddAnimation(new AnimationEffect { Id = "stop", TargetId = "film", Category = AnimationCategory.Media, Preset = MediaPresets.Stop, DurationMs = 1 });
        var controller = new PresentationController([slide], _scheduler);

        var entry = controller.CuesIn(controller.EntryWindow()!.Value);
        Assert.Empty(entry.Due(399));
        Assert.Equal(MediaPresets.Play, Assert.Single(entry.Due(400)).Preset);
        Assert.Empty(entry.Rest());

        controller.Advance();
        Assert.Equal(["stop"], controller.CuesIn(controller.CurrentStepWindow()!.Value).Rest().Select(effect => effect.Id));
    }

    [Fact]
    public void Stepping_back_names_the_media_whose_start_was_undone()
    {
        var slide = With(Slide(Fade("a", AnimationTrigger.OnClick)), MediaStart.InClickSequence);
        var controller = new PresentationController([slide], _scheduler);
        controller.Advance();
        controller.Advance();
        Assert.Empty(controller.MediaNotStartedAt(controller.FrozenTimeMs()));

        controller.Back();
        Assert.Equal(["film"], controller.MediaNotStartedAt(controller.FrozenTimeMs()));
    }

    [Fact]
    public void A_medium_that_stops_another_passes_its_click_on()
    {
        var slide = Slide(new AnimationEffect { Id = "x", TargetId = "other", Category = AnimationCategory.Media, Preset = MediaPresets.Stop, TriggerShapeId = "film" });
        var controller = new PresentationController([slide], _scheduler);

        Assert.True(controller.TriggersPassOver("film"));
        Assert.False(controller.TriggersItself("film"));
        Assert.Equal(["x"], controller.CuesIn(controller.Trigger("film")!.Value, "film").Rest().Select(effect => effect.Id));
    }

    [Fact]
    public void The_media_effects_are_rows_of_the_animation_timeline()
    {
        var slide = With(Slide(Fade("a", AnimationTrigger.OnClick)), MediaStart.InClickSequence, 0, 3000);
        var view = new AnimationTimeline(_scheduler).Build(slide);

        Assert.Equal([1, 2], view.Rows.Select(row => row.ClickNumber));
        Assert.Equal(3000, view.Rows[1].EndMs - view.Rows[1].StartMs);
    }

    [Fact]
    public void An_effect_after_a_medium_of_unknown_length_waits_until_the_show_learns_it()
    {
        var slide = With(Slide(Fade("a", AnimationTrigger.OnClick)), MediaStart.WithPrevious);
        slide.AddAnimation(Fade("later", AnimationTrigger.AfterPrevious));
        var effects = slide.Animations;
        var arranged = Slide(effects.First(effect => effect.Category == AnimationCategory.Media), effects.First(effect => effect.Id == "later"), effects.First(effect => effect.Id == "a"));
        var controller = new PresentationController([arranged], _scheduler, learnsMediaLengths: true);

        Assert.Equal(AnimationEffect.LongestTimingMs + 500, controller.EntryWindow()!.Value.EndMs);
        Assert.True(controller.LearnMediaLength(arranged, "film", 4000));
        Assert.Equal(4500, controller.EntryWindow()!.Value.EndMs);
        Assert.False(controller.LearnMediaLength(arranged, "film", 9000));
        Assert.Equal(501, new PresentationController([arranged], _scheduler).EntryWindow()!.Value.EndMs);
    }

    [Fact]
    public void A_play_effect_without_its_medium_holds_nothing_back()
    {
        var slide = new Slide("s", SlideLayout.Blank);
        slide.AddAnimation(new AnimationEffect { Id = "p", TargetId = "gone", Category = AnimationCategory.Media, Preset = MediaPresets.Play, Trigger = AnimationTrigger.WithPrevious, DurationMs = 1 });
        slide.AddAnimation(Fade("later", AnimationTrigger.AfterPrevious));

        Assert.Equal(501, new PresentationController([slide], _scheduler, learnsMediaLengths: true).EntryWindow()!.Value.EndMs);
    }
}
