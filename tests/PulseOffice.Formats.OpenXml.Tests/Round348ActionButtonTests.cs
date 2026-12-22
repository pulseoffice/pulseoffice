using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round348ActionButtonTests
{
    private readonly ThemeCatalog _themes = new();
    private readonly MasterFactory _masters = new();

    private Presentation Deck()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        slide.Add(new ObjectElement
        {
            Id = "b",
            Bounds = new DocumentRect(new Twip(1000), new Twip(1000), new Twip(900), new Twip(900)),
            Content = new ShapeObject { Id = "b", Shape = ShapeKind.ActionButtonForwardNext },
        });
        slide.SetInteraction(new InteractiveAction { TargetId = "b", Kind = InteractionKind.NextSlide });
        deck.AddExisting(slide);
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank));
        return deck;
    }

    [Fact]
    public void An_action_button_keeps_its_shape_and_its_action_in_both_formats()
    {
        foreach (var back in new[] { Through(new PptxWriter(), new PptxReader(_themes, _masters)), Through(new OdpWriter(), new OdpReader(_themes, _masters)) })
        {
            var slide = back.Slides[0];
            var button = slide.Elements.OfType<ObjectElement>().Single(element => element.Content is ShapeObject);
            Assert.Equal(ShapeKind.ActionButtonForwardNext, ((ShapeObject)button.Content).Shape);
            Assert.Equal(InteractionKind.NextSlide, slide.Interaction(button.Id)?.Kind);
        }
    }

    private Presentation Through(IPresentationWriter writer, IPresentationReader reader)
    {
        using var buffer = new MemoryStream();
        Assert.True(writer.Write(Deck(), buffer).Succeeded);
        buffer.Position = 0;
        return reader.Read(buffer).Value!;
    }
}
