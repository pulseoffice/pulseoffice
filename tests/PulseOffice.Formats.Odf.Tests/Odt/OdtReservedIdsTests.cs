using PulseOffice.Documents;
using PulseOffice.Formats.Odf.Odt;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class OdtReservedIdsTests
{
    [Fact]
    public void Ids_read_from_the_file_are_never_handed_out_again()
    {
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(OdtRoundTripTests.Sample(), stream).Succeeded);
        stream.Position = 0;
        var document = new OdtReader().Read(stream).Value!;

        var taken = new DocumentIdInventory().Ids(document).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("ct1", taken);
        foreach (var prefix in new[] { "ct", "c", "ftn", "p", "img" })
            Assert.DoesNotContain(document.NextId(prefix), taken);
    }
}
