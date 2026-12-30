using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Design;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DirectedTextTests(HeadlessDesktopSession headless)
{
    private static TextLayout Laid(string text, double width, TextAlignment alignment = TextAlignment.Start)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = alignment, FlowDirection = FlowDirection.RightToLeft };
        block.Measure(new Size(width, double.PositiveInfinity));
        block.Arrange(new Rect(0, 0, width, 500));
        return block.TextLayout;
    }

    [Theory]
    [InlineData("إغلاق PulseOffice.", '.')]
    [InlineData("صورة SVG…", '…')]
    [InlineData("SVG:", ':')]
    public Task A_final_mark_after_a_latin_word_is_drawn_at_the_left_end(string text, char mark) => headless.Session.Dispatch(() =>
    {
        var first = Laid(text, 400).TextLines[0].TextRuns.OfType<ShapedTextRun>().First();
        Assert.Equal(mark.ToString(), first.Text.ToString());
    }, CancellationToken.None);

    [Theory]
    [InlineData(TextAlignment.Start)]
    [InlineData(TextAlignment.Center)]
    public Task The_space_at_a_wrapped_line_end_never_pushes_the_first_letter_out(TextAlignment alignment) => headless.Session.Dispatch(() =>
    {
        const string text = "التطبيق: السجل وشريط الحالة والحافظة. هو نفسه في كل وحدات المجموعة.";
        for (var width = 100; width < 180; width++)
        {
            var lines = Laid(text, width, alignment).TextLines;
            Assert.Equal(text.Length, lines.Sum(line => line.Length - line.TextRuns.OfType<TextEndOfParagraph>().Count()));
            Assert.All(lines, line => Assert.True(line.Width > width || line.Start + line.WidthIncludingTrailingWhitespace <= width + 0.01));
        }
    }, CancellationToken.None);

    [Theory]
    [InlineData(FlowDirection.LeftToRight, TextAlignment.Start)]
    [InlineData(FlowDirection.LeftToRight, TextAlignment.Center)]
    public Task A_text_without_spaces_breaks_between_its_words(FlowDirection flow, TextAlignment alignment) => headless.Session.Dispatch(() =>
    {
        const string text = "เอกสารภาษาไทยก็มีความสุขเอกสารภาษาไทยก็มีความสุข";
        var words = new PulseOffice.Foundation.Text.UnspacedWords();
        for (var width = 90; width < 130; width += 5)
        {
            var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = alignment, FlowDirection = flow };
            block.Measure(new Size(width, double.PositiveInfinity));
            block.Arrange(new Rect(0, 0, width, 500));
            var lines = block.TextLayout.TextLines;

            Assert.True(lines.Count > 1);
            Assert.Equal(text, string.Concat(lines.SelectMany(line => line.TextRuns).OfType<ShapedTextRun>().Select(run => run.Text.ToString())));
            Assert.All(lines.Skip(1), line => Assert.True(words.StartsAt(text, line.FirstTextSourceIndex)));
            Assert.All(lines, line => Assert.True(line.Start >= 0 && line.Start + line.Width <= width + 0.01));
        }
    }, CancellationToken.None);

    [Fact]
    public Task The_frames_of_date_and_number_follow_the_master_and_are_never_mirrored() => headless.Session.Dispatch(() =>
    {
        var places = new SlideChromePlaces();
        var master = new MasterDirection().RightToLeft(new MasterFactory().CreateStandard(new ThemeCatalog().Default), SlideSize.Widescreen);
        var overlay = new FooterPlaceholderOverlay(places, new FooterPlaceholderScene(master, master.Template(SlideLayout.TitleOnly), SlideSize.Widescreen, MasterElements.All), 320, 180);

        Assert.Equal(FlowDirection.LeftToRight, overlay.FlowDirection);
        Assert.True(overlay.Boxes.Single(box => box.Kind == ChromeKind.Date).Left > 0.5);
        Assert.True(overlay.Boxes.Single(box => box.Kind == ChromeKind.Number).Left < 0.1);
    }, CancellationToken.None);
}
