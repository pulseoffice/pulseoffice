namespace PulseOffice.Documents.Editing;

public sealed record EmphasisSpan(char Marker, int Open, int Close);

public interface IEmphasisMarkers
{
    EmphasisSpan? Find(string paragraph, int end);
}

public sealed class EmphasisMarkers : IEmphasisMarkers
{
    public EmphasisSpan? Find(string paragraph, int end)
    {
        var close = end - 1;
        if (close < 2 || close >= paragraph.Length || paragraph[close] is not ('*' or '_') ) return null;
        var marker = paragraph[close];
        if (char.IsWhiteSpace(paragraph[close - 1]) || paragraph[close - 1] == marker) return null;
        var open = paragraph.LastIndexOf(marker, close - 1);
        if (open < 0 || close - open < 2 || char.IsWhiteSpace(paragraph[open + 1])) return null;
        if (open > 0 && (char.IsLetterOrDigit(paragraph[open - 1]) || paragraph[open - 1] == marker)) return null;
        return new EmphasisSpan(marker, open, close);
    }
}
