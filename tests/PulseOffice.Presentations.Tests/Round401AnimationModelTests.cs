using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class Round401AnimationModelTests
{
    private static Slide Slide(string id, params string[] elements)
    {
        var slide = new Slide(id, SlideLayout.Blank);
        foreach (var element in elements)
            slide.Add(new TextElement { Id = element, Text = new PulseOffice.Text.Rich.RichText(PulseOffice.Text.Rich.PlaceholderRole.Free, [new PulseOffice.Text.Rich.TextParagraph(element)]), Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(2), Twip.FromCentimeters(1)) });
        return slide;
    }

    [Fact]
    public void A_new_effect_starts_on_click_when_the_slide_has_only_triggered_effects()
    {
        var slide = Slide("s", "title", "sub");
        slide.AddAnimation(new AnimationEffect { Id = "t", TargetId = "sub", TriggerShapeId = "title" });
        Assert.Equal(AnimationTrigger.OnClick, slide.NewEffectTrigger());
        slide.AddAnimation(new AnimationEffect { Id = "m", TargetId = "title" });
        Assert.Equal(AnimationTrigger.AfterPrevious, slide.NewEffectTrigger());
    }

    [Fact]
    public void The_leaving_slide_keeps_the_look_its_effects_gave_it_after_the_show_moves_on()
    {
        var first = Slide("one", "a");
        first.AddAnimation(new AnimationEffect { Id = "in", TargetId = "a", Trigger = AnimationTrigger.OnClick });
        var second = Slide("two", "a");
        var controller = new PresentationController([first, second], new AnimationScheduler());
        controller.Advance();
        var leaving = controller.VisualsAt(controller.FrozenTimeMs());
        Assert.Equal(1, leaving("a").Opacity);

        controller.Advance();

        Assert.Equal(1, leaving("a").Opacity);
    }

    [Fact]
    public void The_animation_painter_copies_effects_with_new_ids_and_replaces_the_target_effects()
    {
        var slide = Slide("s", "source", "target");
        slide.AddAnimation(new AnimationEffect { Id = "s.anim1", TargetId = "source", Preset = "fly-in", Subtype = "from-left", Repeat = 2, Rewind = true, TextBy = TextIterationUnit.Word, TriggerShapeId = "target" });
        slide.AddAnimation(new AnimationEffect { Id = "s.anim2", TargetId = "target", Category = AnimationCategory.Exit });
        var painting = new AnimationPainting();

        var painted = painting.Painted(slide, painting.Sample(slide, "source"), "target");

        Assert.Equal(2, painted.Count);
        var copy = painted.Single(effect => effect.TargetId == "target");
        Assert.DoesNotContain(copy.Id, slide.Animations.Select(effect => effect.Id));
        Assert.Equal(("fly-in", "from-left", 2, true, TextIterationUnit.Word), (copy.Preset, copy.Subtype, copy.Repeat, copy.Rewind, copy.TextBy));
        Assert.Null(copy.TriggerShapeId);
    }

    [Fact]
    public void A_browsed_sound_is_stored_in_the_presentation_once()
    {
        var deck = new Presentation();
        var import = new SoundImport(new SoundTypes());

        var path = import.Import(deck, "My beep.WAV", [1, 2, 3]);

        Assert.Equal("Media/My_beep.wav", path);
        Assert.Equal(path, import.Import(deck, "copy.wav", [1, 2, 3]));
        Assert.Single(deck.Sounds.All);
        Assert.Null(import.Import(deck, "empty.wav", []));
    }

    [Fact]
    public void The_curve_path_is_written_as_an_arc_not_as_the_curvy_star()
    {
        var registry = new AnimationPresetRegistry();
        Assert.Equal("ooo-motionpath-arc-right", registry.OdfPresetId(AnimationCategory.MotionPath, "curve"));
        Assert.Equal("58", registry.OoxmlPresetId(AnimationCategory.MotionPath, "curve"));
        Assert.Equal("0", registry.OoxmlPresetId(AnimationCategory.MotionPath, MotionPathPresets.Custom));
    }

    [Theory]
    [InlineData(TransitionKind.FallOver)]
    [InlineData(TransitionKind.Origami)]
    [InlineData(TransitionKind.Switch)]
    [InlineData(TransitionKind.Flip)]
    [InlineData(TransitionKind.FerrisWheel)]
    [InlineData(TransitionKind.Rotate)]
    [InlineData(TransitionKind.Orbit)]
    public void Three_dimensional_transitions_fall_back_to_valid_smil_pairs(TransitionKind kind)
    {
        string[] valid = ["miscShapeWipe leftToRight", "miscShapeWipe topToBottom", "miscShapeWipe bottomRight", "clockWipe clockwiseTwelve", "miscShapeWipe cornersOut", "miscShapeWipe cornersIn"];
        foreach (var form in new TransitionFamilies().Find(kind)!.Forms)
            Assert.Contains(string.Join(' ', form.Smil.Split(' ').Take(2)), valid);
    }
}
