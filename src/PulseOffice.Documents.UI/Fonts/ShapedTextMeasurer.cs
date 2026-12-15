using PulseOffice.Documents.Layout.Measurement;
using PulseOffice.Typography.OpenType.Metrics;
using PulseOffice.Typography.Shaping;

namespace PulseOffice.Documents.UI.Fonts;

public sealed class ShapedTextMeasurer(ITextMeasurer inner, IFontFileLocator locator, ITextShaper shaper, IComplexScriptSegmenter segmenter) : ITextMeasurer
{
    public FontMetrics Metrics(FontKey font) => inner.Metrics(font);

    public IReadOnlyList<double> Advances(FontKey font, string text)
    {
        var advances = inner.Advances(font, text);
        var spans = segmenter.Spans(text);
        if (spans.Count == 0 || locator.Find(font.Family, font.Bold, font.Italic) is not { } face) return advances;

        double[]? shaped = null;
        foreach (var span in spans)
        {
            var result = shaper.Shape(face, text, span);
            if (!result.Complete) continue;
            shaped ??= [.. advances];
            for (var i = span.Start; i < span.End; i++) shaped[i] = 0;
            foreach (var glyph in result.Glyphs)
            {
                var cluster = glyph.Cluster >= span.Start && glyph.Cluster < span.End ? glyph.Cluster : span.Start + glyph.Cluster;
                if (cluster < span.Start || cluster >= span.End) cluster = span.Start;
                shaped[cluster] += glyph.Advance * font.Size;
            }
        }
        return shaped ?? advances;
    }
}
