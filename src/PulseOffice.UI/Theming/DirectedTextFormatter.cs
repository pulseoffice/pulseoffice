using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using PulseOffice.Foundation.Text;

namespace PulseOffice.UI.Theming;

public sealed class DirectedTextFormatter(TextFormatter formatter) : TextFormatter
{
    private readonly UnspacedLineEnds _ends = new(new SyllableClusters(), new UnspacedWords());

    public override TextLine? FormatLine(
        ITextSource textSource, int firstTextSourceIndex, double paragraphWidth, TextParagraphProperties paragraphProperties, TextLineBreak? previousLineBreak = null) =>
        FormatLine(textSource, firstTextSourceIndex, paragraphWidth, paragraphProperties, previousLineBreak, null);

    public override TextLine? FormatLine(
        ITextSource textSource, int firstTextSourceIndex, double paragraphWidth, TextParagraphProperties paragraphProperties, TextLineBreak? previousLineBreak,
        TextRunCache? textRunCache)
    {
        ArgumentNullException.ThrowIfNull(paragraphProperties);
        var source = new SeparatedSource(textSource);
        if (_ends.WasMoved(previousLineBreak)) (previousLineBreak, textRunCache) = (null, null);
        var line = formatter.FormatLine(source, firstTextSourceIndex, paragraphWidth, paragraphProperties, previousLineBreak, textRunCache);
        if (line is not null && double.IsFinite(paragraphWidth) && _ends.Settle(formatter, source, line, firstTextSourceIndex, paragraphWidth, paragraphProperties) is { } whole)
        {
            line.Dispose();
            return whole;
        }
        if (line is null || paragraphProperties.FlowDirection != FlowDirection.RightToLeft || !PushedOut(line, paragraphWidth)) return line;

        var end = firstTextSourceIndex + line.Length;
        var settled = formatter.FormatLine(
            new HangingSpaceSource(source, end - line.TrailingWhitespaceLength, end), firstTextSourceIndex, paragraphWidth, paragraphProperties, null, null);
        if (settled is null || settled.Length != line.Length)
        {
            settled?.Dispose();
            return line;
        }
        line.Dispose();
        return settled;
    }

    private static bool PushedOut(TextLine line, double paragraphWidth) =>
        double.IsFinite(paragraphWidth) && line.TrailingWhitespaceLength > 0 && line.Width <= paragraphWidth
        && line.Start + line.WidthIncludingTrailingWhitespace > paragraphWidth;

    private sealed class SeparatedSource(ITextSource source) : ITextSource
    {
        public TextRun? GetTextRun(int textSourceIndex) =>
            source.GetTextRun(textSourceIndex) is { } run ? run is TextEndOfParagraph { Text.IsEmpty: true, Length: 1 } ? new ParagraphSeparator() : run : null;
    }

    private sealed class ParagraphSeparator : TextEndOfParagraph
    {
        private const string Separator = "\u2029";

        public override ReadOnlyMemory<char> Text => Separator.AsMemory();
    }

    private sealed class HangingSpaceSource(ITextSource source, int from, int to) : ITextSource
    {
        private const double VanishingSize = 0.001;

        public TextRun? GetTextRun(int textSourceIndex)
        {
            if (source.GetTextRun(textSourceIndex) is not { } run) return null;
            if (run is not TextCharacters { Properties: { } properties } || textSourceIndex >= to || textSourceIndex + run.Length <= from) return run;
            return textSourceIndex < from
                ? new TextCharacters(run.Text[..(from - textSourceIndex)], properties)
                : new TextCharacters(run.Text[..Math.Min(run.Length, to - textSourceIndex)], Vanishing(properties));
        }

        private static GenericTextRunProperties Vanishing(TextRunProperties properties) =>
            new(properties.Typeface, VanishingSize, cultureInfo: properties.CultureInfo);
    }
}

public static class DirectedTextBuilder
{
    public static AppBuilder WithDirectedText(this AppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.With(TextFormatter.Current is DirectedTextFormatter current ? current : (TextFormatter)new DirectedTextFormatter(TextFormatter.Current));
    }
}
