using PulseOffice.Formats.Odf;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round365OdpTransitionTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly ISlideFactory _slides = new SlideFactory();

    [Fact]
    public void Every_transition_kind_reads_back_from_odp_and_no_loss_is_declared_for_it()
    {
        var master = _masters.CreateStandard(_themes.Default);
        var deck = new Presentation { Theme = _themes.Default, Master = master };
        var kinds = Enum.GetValues<TransitionKind>().Where(kind => kind != TransitionKind.None).ToList();
        foreach (var kind in kinds)
        {
            var slide = _slides.Create(deck.NextId(), master, SlideLayout.Blank);
            slide.Transition = new SlideTransition { Kind = kind };
            deck.AddExisting(slide);
        }

        Assert.DoesNotContain(new OdpWriter().CheckFidelity(deck).Losses, loss => loss.Code == "ODP021");
        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        var read = new OdpReader(_themes, _masters).Read(new MemoryStream(buffer.ToArray())).Value!;

        Assert.Equal(kinds, read.Slides.Select(slide => slide.Transition.Kind));
    }
}
