using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Platform.Media;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class ShowMediaStartTests(HeadlessDesktopSession headless)
{
    private readonly UiThreadSession _session = headless.Session;

    private sealed class FakePlayback : IMediaPlayback
    {
        public int Plays { get; private set; }
        public bool Disposed { get; private set; }
        public MediaInfo? Info => new(Duration, true, false, 0, 0);
        public TimeSpan Duration => TimeSpan.FromSeconds(10);
        public TimeSpan Position { get; private set; }
        public bool IsPlaying { get; private set; }
        public double Volume { get; set; } = 1;
        public event EventHandler<TimeSpan>? PositionChanged { add { } remove { } }
        public event EventHandler? Ended;
        public event EventHandler<MediaFrame>? FrameReady { add { } remove { } }
        public Task<bool> OpenAsync(MediaSource source, CancellationToken ct = default) => Task.FromResult(true);

        public void Play()
        {
            Plays++;
            IsPlaying = true;
        }

        public void Pause() => IsPlaying = false;
        public void Stop() => IsPlaying = false;
        public void Seek(TimeSpan position) => Position = position;

        public void Dispose()
        {
            Disposed = true;
            IsPlaying = false;
        }

        public void End() => Ended?.Invoke(this, EventArgs.Empty);
    }

    private sealed class Player
    {
        private readonly MediaVolumeCurve _curve = new();

        public List<(string Id, FakePlayback Playback)> Opened { get; } = [];

        public List<string> HandedOver { get; } = [];

        public bool Available { get; init; } = true;

        public TaskCompletionSource? Gate { get; init; }

        public FakePlayback Last => Opened[^1].Playback;

        public ShowMediaOptions Options => new(OpenAsync, media =>
        {
            HandedOver.Add(media.Id);
            return Task.CompletedTask;
        }, new PulseOffice.Localization.TextCatalog());

        private async Task<MediaSession?> OpenAsync(MediaElement media)
        {
            if (Gate is { } gate) await gate.Task.ConfigureAwait(true);
            if (!Available) return null;
            var playback = new FakePlayback();
            Opened.Add((media.Id, playback));
            return new MediaSession(playback, new MediaPlaybackSettings { Loop = media.Loop }, _curve);
        }
    }

    private readonly IMediaStarts _starts = new MediaStarts();

    private MediaElement Media(string id) => new()
    {
        Id = id,
        Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(4), Twip.FromCentimeters(4)),
        Kind = MediaKind.Video,
        Data = [0],
        MimeType = "video/mp4",
    };

    private Slide Slide(string id, MediaElement? media, MediaStart start = MediaStart.WhenClicked)
    {
        var slide = new Slide(id, SlideLayout.Blank);
        if (media is null) return slide;
        slide.Add(media);
        foreach (var effect in _starts.With(slide, media.Id, new MediaStartChoice(start))) slide.AddAnimation(effect);
        return slide;
    }

    private AnimationEffect Command(string id, string target, string preset, AnimationTrigger trigger = AnimationTrigger.OnClick) =>
        new() { Id = id, TargetId = target, Category = AnimationCategory.Media, Preset = preset, Trigger = trigger, DurationMs = 1 };

    private Task Show(Player player, IReadOnlyList<Slide> slides, Action<PresentationWindow> run, bool withoutAnimation = false, bool loop = false) => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        suite.Activate(ModuleKind.Presentations);
        var renderer = new SlideRenderer(suite.Service<PulseOffice.UI.Controls.Shapes.IDrawingObjectRenderer>(), suite.Service<PulseOffice.Localization.ITextCatalog>());
        var window = new PresentationWindow(suite.Deck.Deck, suite.Service<IAnimationScheduler>(), renderer,
            new PresentationOptions(0, loop) { Playlist = slides, Media = player.Options, WithoutAnimation = withoutAnimation, EndOfShowText = "end" });
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            run(window);
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }

        Assert.All(player.Opened, opened => Assert.True(opened.Playback.Disposed));
    }, CancellationToken.None);

    private static void Press(PresentationWindow window, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    private static void Finish(PresentationWindow window)
    {
        window.FinishStep();
        Dispatcher.UIThread.RunJobs();
    }

    private static void Next(PresentationWindow window)
    {
        Finish(window);
        Press(window, Key.Right);
        Finish(window);
    }

    [Fact]
    public Task Round339_the_presenter_starts_a_medium_clicked_in_its_preview()
    {
        var player = new Player();
        return Show(player, [Slide("a", Media("film"))], window =>
        {
            Finish(window);
            Assert.Equal(["film"], window.CurrentMedia.Select(media => media.Id));

            Assert.True(window.ActivateExternal(window.CurrentMedia[0]));
            Dispatcher.UIThread.RunJobs();

            Assert.True(player.Last.IsPlaying);
        });
    }

    [Fact]
    public Task A_medium_with_the_slide_starts_by_itself_and_stops_when_the_slide_is_left()
    {
        var player = new Player();
        return Show(player, [Slide("a", Media("film"), MediaStart.WithPrevious), Slide("b", null)], window =>
        {
            Finish(window);
            Assert.True(player.Last.IsPlaying);
            Next(window);
            Assert.Equal("b", window.CurrentSlide!.Id);
            Assert.True(player.Last.Disposed);
            Press(window, Key.Left);
            Assert.Equal(2, player.Opened.Count);
            Assert.True(player.Last.IsPlaying);
        });
    }

    [Fact]
    public Task A_medium_in_the_click_sequence_waits_for_its_click_and_stepping_back_stops_it()
    {
        var player = new Player();
        return Show(player, [Slide("a", Media("film"), MediaStart.InClickSequence)], window =>
        {
            Finish(window);
            Assert.Empty(player.Opened);
            Next(window);
            Assert.True(player.Last.IsPlaying);
            Press(window, Key.Left);
            Assert.True(player.Last.Disposed);
        });
    }

    [Fact]
    public Task Pause_and_stop_effects_command_the_medium()
    {
        var player = new Player();
        var slide = Slide("a", Media("film"), MediaStart.AfterPrevious);
        slide.AddAnimation(Command("pause", "film", MediaPresets.TogglePause));
        slide.AddAnimation(Command("stop", "film", MediaPresets.Stop));
        return Show(player, [slide], window =>
        {
            Next(window);
            Assert.False(player.Last.IsPlaying);
            Assert.False(player.Last.Disposed);
            Next(window);
            Assert.True(player.Last.Disposed);
        });
    }

    [Fact]
    public Task A_medium_across_slides_goes_on_until_its_count_runs_out()
    {
        var player = new Player();
        return Show(player, [Slide("a", Media("film") with { StopAfterSlides = 2 }, MediaStart.WithPrevious), Slide("b", null), Slide("c", null)], window =>
        {
            Next(window);
            Assert.Equal("b", window.CurrentSlide!.Id);
            Assert.True(player.Last.IsPlaying);
            Next(window);
            Assert.True(player.Last.Disposed);
            Assert.Single(player.Opened);
        });
    }

    [Fact]
    public Task The_end_of_the_show_silences_what_plays_across_slides()
    {
        var player = new Player();
        return Show(player, [Slide("a", Media("film") with { StopAfterSlides = MediaElement.EverySlide }, MediaStart.WithPrevious)], window =>
        {
            Assert.True(player.Last.IsPlaying);
            Press(window, Key.Right);
            Assert.Equal(ShowCurtain.End, window.Screen);
            Assert.True(player.Last.Disposed);
        }, withoutAnimation: true);
    }

    [Fact]
    public Task Without_a_player_the_system_one_opens_once_by_itself()
    {
        var player = new Player { Available = false };
        return Show(player, [Slide("a", Media("film"), MediaStart.WithPrevious), Slide("b", null)], window =>
        {
            Press(window, Key.Right);
            Press(window, Key.Left);
            Assert.Equal(["film"], player.HandedOver);
        }, withoutAnimation: true);
    }

    [Fact]
    public Task A_medium_that_opens_after_the_slide_is_left_never_plays() => _session.Dispatch(async () =>
    {
        var player = new Player { Gate = new TaskCompletionSource() };
        var stage = new ShowMediaStage(player.Options, _ => default);
        var slide = Slide("a", Media("film"), MediaStart.WithPrevious);
        stage.Enter(slide);
        stage.Perform(slide.Animations);
        stage.Enter(Slide("b", null));
        player.Gate.SetResult();
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.True(player.Last.Disposed);
        Assert.Equal(0, player.Last.Plays);
        Assert.Empty(player.HandedOver);
        Assert.Empty(stage.Layer.Children);
    }, CancellationToken.None);

    [Fact]
    public Task A_hidden_and_full_screen_medium_shows_only_while_it_plays() => _session.Dispatch(() =>
    {
        var player = new Player();
        var stage = new ShowMediaStage(player.Options, _ => new Rect(10, 10, 20, 20));
        stage.Layer.Measure(new Size(400, 300));
        stage.Layer.Arrange(new Rect(0, 0, 400, 300));
        var slide = Slide("a", Media("film") with { HideWhenStopped = true, FullScreen = true }, MediaStart.WithPrevious);
        stage.Enter(slide);
        Assert.True(stage.Conceals(slide, "film"));

        stage.Perform(slide.Animations);
        Assert.False(stage.Conceals(slide, "film"));
        Assert.Equal((400, 300), (stage.Layer.Children[0].Width, stage.Layer.Children[0].Height));

        player.Last.End();
        Assert.True(stage.Conceals(slide, "film"));
        Assert.Empty(stage.Layer.Children);
        Assert.True(player.Last.Disposed);
        return Task.CompletedTask;
    }, CancellationToken.None);

    private (PresentationController Controller, ShowAnimator Animator, ShowStepPlayer Steps, List<string> Settled) Timeline(Slide slide)
    {
        var controller = new PresentationController([slide], new AnimationScheduler(), learnsMediaLengths: true);
        var animator = new ShowAnimator();
        var settled = new List<string>();
        var steps = new ShowStepPlayer(controller, animator, new ShowMediaStage(null, _ => default), _ => { }, () => settled.Add("frozen"), () => settled.Add("settled"));
        return (controller, animator, steps, settled);
    }

    private Slide Followed()
    {
        var slide = Slide("s1", Media("m1"), MediaStart.WithPrevious);
        slide.AddAnimation(new AnimationEffect { Id = "f", TargetId = "other", Trigger = AnimationTrigger.AfterPrevious, DurationMs = 100 });
        slide.AddAnimation(new AnimationEffect { Id = "c", TargetId = "third", Trigger = AnimationTrigger.OnClick, DurationMs = 100 });
        return slide;
    }

    [Fact]
    public Task The_running_step_waits_for_the_length_measured_when_the_medium_opens() => _session.Dispatch(() =>
    {
        var (controller, animator, steps, settled) = Timeline(Followed());
        steps.PlayWindow(controller.EntryWindow()!.Value);
        var runs = animator.Runs;

        steps.Learn(new ShowMediaLength(controller.Current!, "m1", 5000));

        Assert.Equal((0, 5100), controller.EntryWindow());
        Assert.True(animator.IsRunning);
        Assert.Equal(runs + 1, animator.Runs);
        animator.Finish();
        Assert.Equal(["frozen"], settled);
    }, CancellationToken.None);

    [Fact]
    public Task A_length_measured_after_the_step_only_settles_the_picture() => _session.Dispatch(() =>
    {
        var (controller, animator, steps, settled) = Timeline(Followed());

        steps.Learn(new ShowMediaLength(controller.Current!, "m1", 5000));
        steps.Learn(new ShowMediaLength(controller.Current!, "m1", 9000));

        Assert.False(animator.IsRunning);
        Assert.Equal(["settled"], settled);
        Assert.Equal((0, 5100), controller.EntryWindow());
    }, CancellationToken.None);

    [Fact]
    public Task The_stage_tells_the_length_of_every_medium_it_opens_and_of_one_it_cannot() => _session.Dispatch(() =>
    {
        foreach (var (available, expected) in new[] { (true, 10000), (false, 1) })
        {
            var slide = Slide("s1", Media("m1"));
            var measured = new List<ShowMediaLength>();
            var stage = new ShowMediaStage(new Player { Available = available }.Options, _ => default);
            stage.Measured += (_, length) => measured.Add(length);
            stage.Enter(slide);
            _ = stage.ActivateAsync((MediaElement)slide.Find("m1")!);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new ShowMediaLength(slide, "m1", expected), Assert.Single(measured));
            stage.Clear();
        }
    }, CancellationToken.None);
}
