using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Printing.Tests;

public sealed class ClusterAdvancesTests
{
    private readonly ClusterAdvances _advances = new();

    [Fact]
    public void A_ligature_shares_its_width_among_its_letters()
    {
        Assert.Equal([5.0, 6, 6, 6, 4], _advances.Spread("office"[..5], [(0, 5), (1, 18), (4, 4)]));
    }

    [Fact]
    public void A_combining_mark_takes_no_width_of_its_own()
    {
        Assert.Equal([8.0, 0, 3], _advances.Spread("éi", [(0, 8), (0, 0), (2, 3)]));
    }

    [Fact]
    public void Right_to_left_clusters_keep_their_letters()
    {
        Assert.Equal([1.0, 2, 3], _advances.Spread("abc", [(2, 3), (1, 2), (0, 1)]));
    }
}
