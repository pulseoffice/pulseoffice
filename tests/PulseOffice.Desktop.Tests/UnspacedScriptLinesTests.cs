using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class UnspacedScriptLinesTests(HeadlessDesktopSession headless)
{
    private readonly SyllableClusters _clusters = new();

    [Theory]
    [InlineData("ขณะที่มีการป้องกัน การติดตามจะเปิดอยู่เสมอและจะยอมรับหรือปฏิเสธการเปลี่ยนแปลงไม่ได้หากไม่มีรหัสผ่าน")]
    [InlineData("รหัสผ่านของการป้องกันเอกสารไม่ถูกเขียนลงใน DOCX: การป้องกันยังคงอยู่ แต่ Word เอาออกได้โดยไม่ต้องใช้รหัสผ่าน")]
    public Task A_long_text_measured_and_arranged_at_other_widths_never_cuts_a_syllable(string text) => headless.Session.Dispatch(() =>
    {
        var block = new TextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap };
        for (var width = 70.0; width < 560; width += 5.3)
        {
            block.Measure(new Size(width + 40, 4000));
            block.Measure(new Size(width, 4000));
            block.Arrange(new Rect(0, 0, width, block.DesiredSize.Height));
            var lines = block.TextLayout.TextLines;

            Assert.Equal(text.Length, lines.Sum(line => line.Length) - (lines[^1].Length + lines[^1].FirstTextSourceIndex - text.Length));
            Assert.All(lines.Skip(1), line => Assert.False(_clusters.Splits(text, line.FirstTextSourceIndex), $"{width}: {text[..line.FirstTextSourceIndex]}|"));
        }
    }, CancellationToken.None);
}
