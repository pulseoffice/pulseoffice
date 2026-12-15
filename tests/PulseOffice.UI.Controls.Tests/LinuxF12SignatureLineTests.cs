using Avalonia;
using PulseOffice.Document.Forms;
using PulseOffice.UI.Controls.Forms;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class LinuxF12SignatureLineTests
{
    [Theory]
    [InlineData(1.0)]
    public void The_instructions_fit_inside_a_standard_signature_line(double zoom)
    {
        var height = SignatureLineObject.StandardSize.Height.ToPoints() * zoom;
        var inner = new Rect(0, 0, 200, height).Deflate(new Thickness(10, 8));

        Assert.True(new SignatureLineRenderer().FooterBottom(inner) <= inner.Bottom + 8);
    }
}
