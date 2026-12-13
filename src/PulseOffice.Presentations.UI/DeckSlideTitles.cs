using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed class DeckSlideTitles
{
    private const int Longest = 60;

    public string? Title(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var title = slide.Elements.OfType<TextElement>().FirstOrDefault(element => element.Text.Role is PlaceholderRole.Title)?.Text.PlainText;
        if (string.IsNullOrWhiteSpace(title)) return null;
        var line = string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= Longest ? line : string.Concat(line.AsSpan(0, Longest - 1), "…");
    }

    public string Of(Slide slide, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return Title(slide) ?? texts["deck.slide.untitled"];
    }
}
