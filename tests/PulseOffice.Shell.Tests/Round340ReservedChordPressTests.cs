using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round340ReservedChordPressTests
{
    private static readonly ReservedChord AltSpace = new(false, false, true, 0x20);

    [Fact]
    public void Alt_chords_are_relayed_down_and_up_and_the_list_is_read_again_on_refresh()
    {
        var table = new HashSet<ReservedChord> { AltSpace };
        var reads = 0;
        var presses = new ReservedChordPresses(() =>
        {
            reads++;
            return table.ToHashSet();
        });

        Assert.Equal(new ReservedChordPress(AltSpace, true), presses.Key(0x0104, AltSpace));
        Assert.Equal(new ReservedChordPress(AltSpace, false), presses.Key(0x0105, AltSpace with { Alt = false }));
        Assert.Null(presses.Key(0x0101, AltSpace));

        table.Clear();
        presses.Refresh();
        Assert.Null(presses.Key(0x0104, AltSpace));
        Assert.Equal(2, reads);
    }
}
