using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Zoom;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round339VideoFrameTests
{
    [Fact]
    public void An_inserted_video_takes_the_proportions_and_poster_of_its_clip()
    {
        var deck = new Presentation();
        var slide = new Slide("s1", SlideLayout.Blank);
        deck.AddExisting(slide);
        var target = new DeckTarget(deck, new DeckActions(deck, new UndoStack(), new SlideFactory(), new FakeTextCatalog()), () => slide, () => 0, () => { },
            _ => { }, () => false, () => null, () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null);
        var insertion = new DeckFileInsertion(new ActiveDeckContext(), null!, null!);

        var placed = insertion.PlaceMedia(target, slide, "clip.mp4", "video/mp4", [1], new MediaLook(320, 240, [9]));

        Assert.Equal(4.0 / 3, (double)placed.Bounds.Width.Value / placed.Bounds.Height.Value, 2);
        Assert.Equal([9], placed.PosterData);
    }
}
