using PulseOffice.Drawing.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class VectorPictureTests
{
    private const string Head = "<svg xmlns=\"http://www.w3.org/2000/svg\" ";

    [Theory]
    [InlineData("viewBox=\"0 0 10 10\"><path d=\"M0 0 L9 9\"/></svg>", true)]
    [InlineData("viewBox=\"0 0 10 10\"><text x=\"1\" y=\"5\">a</text></svg>", false)]
    [InlineData("viewBox=\"0 0 30 10\"><path d=\"M0 0 L9 9\"/></svg>", false)]
    public void Outlines_cover_only_square_pictures_made_of_plain_shapes(string body, bool covered) =>
        Assert.Equal(covered, new VectorOutlineReader().Covers(Head + body));
}
