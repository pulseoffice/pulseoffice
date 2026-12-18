using PulseOffice.Scripting;
using Xunit;

namespace PulseOffice.Scripting.Tests;

public sealed class ScriptModelDescriptionTests
{
    public sealed record Cropped((double Left, double Top, double Right, double Bottom) Crop, (int, string) Pair);

    [Fact]
    public void Tuple_properties_are_described_by_their_element_names()
    {
        var json = new ScriptModelDescription([]).Json(new Cropped((0.1, 0, 0.25, 0), (3, "x")));

        Assert.Equal("""{"Crop":{"Left":0.1,"Top":0,"Right":0.25,"Bottom":0},"Pair":{"Item1":3,"Item2":"x"}}""", json);
    }
}
