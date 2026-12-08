using Avalonia.Media;
using PulseOffice.Documents.UI.Fonts;
using PulseOffice.Typography.OpenType;
using PulseOffice.Typography.OpenType.Metrics;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FontTableFileTests
{
    [Fact]
    public Task The_font_file_is_assembled_from_the_tables_without_the_native_stream() => FolioScene.Session.Dispatch(() =>
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(FontFamily.Default), out var glyphs));

        var bytes = new FontTableFile(new SfntWriter()).Assemble(glyphs.PlatformTypeface);

        var face = Assert.Single(new FontMetricsReader().Read(bytes));
        Assert.True(face.UnitsPerEm >= 16);
        Assert.True(face.AdvanceOf('M') > 0);
    }, CancellationToken.None);
}
