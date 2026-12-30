using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Text;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class KoreanWordsInLabelsTests(HeadlessDesktopSession headless)
{
    [Theory]
    [InlineData("모서리가 둥근 직사각형")]
    [InlineData("Microsoft Office 형식으로 전자 메일 보내기…")]
    [InlineData("개체를 오른쪽으로 이동(미세)")]
    public Task A_label_never_breaks_inside_a_korean_word(string text) => headless.Session.Dispatch(() =>
    {
        for (var width = 80.0; width < 260; width += 3.3)
        {
            var block = new WordFittedTextBlock { Text = text, FontSize = 13, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
            block.Measure(new Size(width, 400));
            block.Arrange(new Rect(0, 0, Math.Ceiling(block.DesiredSize.Width), Math.Ceiling(block.DesiredSize.Height)));
            var lines = block.TextLayout.TextLines;
            Assert.All(lines.Skip(1), line => Assert.True(char.IsWhiteSpace(text[line.FirstTextSourceIndex - 1]),
                $"{width}: {string.Join(" / ", lines.Select(l => $"{l.FirstTextSourceIndex}+{l.Length}"))} {block.TextWrapping} {block.DesiredSize}"));
            Assert.True(block.TextLayout.Height <= block.DesiredSize.Height + 0.5, $"{width}: {block.TextLayout.Height} in {block.DesiredSize}");
        }
    }, CancellationToken.None);
}
