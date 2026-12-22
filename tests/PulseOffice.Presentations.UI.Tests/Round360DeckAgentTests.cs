using System.Text.Json;
using PulseOffice.Platform.Media;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round360DeckAgentTests
{
    [Fact]
    public void SlideInfoNamesTheSectionOfEverySlide()
    {
        var fixture = new DeckFacadeContractTests.Fixture();
        fixture.Facade.SetSection(1, "Intro");

        using var info = JsonDocument.Parse(fixture.Facade.SlideInfo(2));

        Assert.Equal("Intro", info.RootElement.GetProperty("section").GetString());
    }

    [Fact]
    public void AnimatedTextCanBeGroupedByParagraph()
    {
        var fixture = new DeckFacadeContractTests.Fixture();
        var slide = fixture.Deck.Slides[1];
        var body = slide.Placeholder(PlaceholderRole.Body)!;
        slide.Replace(body with { Text = body.Text with { Paragraphs = [new TextParagraph("a"), new TextParagraph("b") { BulletLevel = 1 }, new TextParagraph("c")] } });
        fixture.Actions.AddAnimation(slide, new AnimationEffect { Id = slide.NextAnimationId(), TargetId = body.Id, Category = AnimationCategory.Entrance, Preset = "fade" });

        fixture.Facade.GroupAnimationText(2, 1, 1);

        Assert.Equal(3, slide.Animations.Count);
        Assert.Equal([AnimationTrigger.OnClick, AnimationTrigger.WithPrevious, AnimationTrigger.OnClick], slide.Animations.Select(effect => effect.Trigger));
    }

    [Fact]
    public void MediaFadesDimThePictureToo()
    {
        var curve = new MediaVolumeCurve();
        var settings = new MediaPlaybackSettings { FadeIn = TimeSpan.FromSeconds(1), FadeOut = TimeSpan.FromSeconds(1), Muted = true };
        var window = new MediaWindow(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));

        Assert.Equal(0.5, curve.PictureAt(settings, window, TimeSpan.FromSeconds(1.5)), 3);
        Assert.Equal(1, curve.PictureAt(settings, window, TimeSpan.FromSeconds(3)), 3);
        Assert.Equal(0.25, curve.PictureAt(settings, window, TimeSpan.FromSeconds(4.75)), 3);
    }
}
