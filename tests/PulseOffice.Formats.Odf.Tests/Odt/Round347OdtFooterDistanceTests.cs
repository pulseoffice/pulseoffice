using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class Round347OdtFooterDistanceTests
{
    [Fact]
    public void The_distance_of_an_absent_footer_survives_a_round_trip()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var page = document.Styles.Page.All.First();
        page.Footer.Enabled = false;
        page.Footer.DistanceWhenOff = new Twip(708);
        using var stream = new MemoryStream();

        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;

        var round = new OdtReader().Read(stream).Value!.Styles.Page.All.First();
        Assert.InRange(round.Footer.DistanceWhenOff?.Value ?? 0, 706, 710);
    }
}
