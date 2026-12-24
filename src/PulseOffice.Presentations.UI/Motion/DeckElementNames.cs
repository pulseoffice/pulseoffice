using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Motion;

public interface IDeckElementNames
{
    string Of(Slide slide, string elementId);
}

public sealed class DeckElementNames(ITextCatalog texts, PulseOffice.UI.Controls.Objects.IObjectNames? objects = null) : IDeckElementNames
{
    private readonly PulseOffice.UI.Controls.Objects.IObjectNames _objects = objects ?? new PulseOffice.UI.Controls.Objects.ObjectNames(texts);

    private const int TextLength = 24;

    public string Of(Slide slide, string elementId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return slide.Find(elementId) switch
        {
            TextElement text when text.Text.PlainText.Trim() is { Length: > 0 } plain => plain[..Math.Min(TextLength, plain.Length)],
            TextElement text => Role(text.Text.Role),
            ObjectElement { Content.Name: { Length: > 0 } name } => name,
            MediaElement { FileName: { Length: > 0 } name } => name,
            MediaElement => texts["deck.placeholder.media"],
            ObjectElement element => _objects.Numbered(element.Content, slide.InZOrder().OfType<ObjectElement>().Select(other => other.Content)),
            _ when slide.Groups.ToList().FindIndex(group => group.Id == elementId) is >= 0 and var index => texts.Format("deck.element.group", index + 1),
            _ => elementId,
        };
    }

    private string Role(PlaceholderRole role) => role switch
    {
        PlaceholderRole.Title => texts["deck.placeholder.title"],
        PlaceholderRole.Subtitle => texts["deck.placeholder.subtitle"],
        PlaceholderRole.Body => texts["deck.placeholder.body"],
        PlaceholderRole.Text => texts["deck.placeholder.text"],
        PlaceholderRole.Picture => texts["deck.placeholder.picture"],
        _ => texts["deck.placeholder.free"],
    };
}
