namespace PulseOffice.Presentations.UI;

public interface IVideoSlideDuration
{
    int Of(Slide slide);

    int Of(Slide slide, int unadvancedMs);
}

public sealed class VideoSlideDuration(IAnimationScheduler scheduler) : IVideoSlideDuration
{
    public const int DefaultSlideMs = 3000;

    public const int LongestSlideMs = 600_000;

    public int Of(Slide slide) => Of(slide, DefaultSlideMs);

    public int Of(Slide slide, int unadvancedMs)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var shown = slide.Transition is { AdvancesAfterTime: true, AdvanceAfterMs: > 0 } transition
            ? transition.AdvanceAfterMs
            : Math.Clamp(unadvancedMs, 1, LongestSlideMs);
        var entering = slide.Transition.IsNone ? 0 : Math.Max(0, slide.Transition.DurationMs);
        var pictures = scheduler.ForPictures();
        var animated = pictures.Duration(pictures.Schedule(slide));
        return (int)Math.Min((long)Math.Max(shown, (long)entering + animated), LongestSlideMs);
    }
}
