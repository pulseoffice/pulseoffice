using Avalonia.Media;
using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Documents.UI.Fonts;
using PulseOffice.Typography.OpenType;
using PulseOffice.Typography.OpenType.Metrics;
using PulseOffice.Typography.Shaping;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class ShapedTextMeasurerTests
{
    private sealed class OneFace(FontMetricsFace face) : IFontFileLocator
    {
        public FontMetricsFace? Find(string family, bool bold, bool italic) => face;
    }

    private sealed class LigatingShaper : ITextShaper
    {
        public ShapedText Shape(FontMetricsFace face, string text, ShapingSpan span) =>
            new([new ShapedGlyph(7, span.Start, 0.5, 0, 0), new ShapedGlyph(8, span.Start + 2, 0.25, 0, 0)], false);
    }

    [Fact]
    public Task Complex_script_words_take_the_width_of_their_shaped_glyphs() => FolioScene.Session.Dispatch(() =>
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(FontFamily.Default), out var glyphs));
        var face = Assert.Single(new FontMetricsReader().Read(new FontTableFile(new SfntWriter()).Assemble(glyphs.PlatformTypeface)));
        var measurer = new ShapedTextMeasurer(new FixedPitchMeasurer(), new OneFace(face), new LigatingShaper(), new ComplexScriptSegmenter());

        var advances = measurer.Advances(new FontKey("Any", 20, false, false), "ab עברי");

        Assert.Equal(advances[0], new FixedPitchMeasurer().Advances(new FontKey("Any", 20, false, false), "a")[0]);
        Assert.Equal([10.0, 0, 5, 0], advances.Skip(3));
    }, CancellationToken.None);
}
