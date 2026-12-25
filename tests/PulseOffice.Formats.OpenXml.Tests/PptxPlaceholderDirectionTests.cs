using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class PptxPlaceholderDirectionTests
{
    [Theory]
    [InlineData(TextDirection.RightToLeft)]
    [InlineData(null)]
    public void The_direction_and_the_start_side_of_a_layout_placeholder_survive(TextDirection? direction)
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var seed = new TextParagraph(string.Empty) { FontSize = 20, Align = TextAlign.Left, Bullet = true, MarginLeft = 36, Indent = -18, Direction = direction, ColorRole = ColorRole.Text };
        var master = new MasterEditing().WithPlaceholderSeed(masters.CreateStandard(themes.Default), SlideLayout.TitleAndContent, PlaceholderRole.Body, seed);
        var deck = new Presentation { Theme = themes.Default, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.TitleAndContent));
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        var back = new PptxReader(themes, masters).Read(buffer).Value!;

        var read = back.Master.Template(SlideLayout.TitleAndContent).Placeholders.First(placeholder => placeholder.Role == PlaceholderRole.Body).Seed;
        Assert.Equal(direction, read.Direction);
        Assert.Equal(TextAlign.Left, read.Align);
        Assert.Equal(36, read.MarginLeft ?? read.EffectiveMarginLeft, 0.5);
        var paragraph = back.Slides[0].Elements.OfType<TextElement>().Last().Text.Paragraphs[0];
        Assert.Equal(direction, paragraph.Direction);
        Assert.Equal(TextAlign.Left, paragraph.Align);
    }
}
