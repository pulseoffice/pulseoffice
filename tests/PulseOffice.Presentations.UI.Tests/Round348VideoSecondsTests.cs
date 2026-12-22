using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348VideoSecondsTests
{
    [Fact]
    public void A_slide_advanced_by_click_lasts_the_chosen_seconds()
    {
        var durations = new VideoSlideDuration(new AnimationScheduler());
        var slide = new Slide("s1", SlideLayout.Blank);
        var timed = new Slide("s2", SlideLayout.Blank) { Transition = new SlideTransition { Advance = AdvanceMode.AfterTime, AdvanceAfterMs = 4000 } };

        Assert.Equal(7500, durations.Of(slide, 7500));
        Assert.Equal(4000, durations.Of(timed, 7500));
    }
}
