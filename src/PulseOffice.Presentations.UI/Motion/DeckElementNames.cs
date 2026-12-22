using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Motion;

public interface IDeckElementNames
{
    string Of(Slide slide, string elementId);
}

public sealed class DeckElementNames(ITextCatalog texts) : IDeckElementNames
{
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
            ObjectElement element => Numbered(slide, Kind(element.Content), element.Id),
            _ when slide.Groups.ToList().FindIndex(group => group.Id == elementId) is >= 0 and var index => texts.Format("deck.element.group", index + 1),
            _ => elementId,
        };
    }

    private string Numbered(Slide slide, string kind, string elementId)
    {
        var ordinal = slide.InZOrder().OfType<ObjectElement>().Where(other => Kind(other.Content) == kind)
            .TakeWhile(other => other.Id != elementId).Count() + 1;
        return texts.Format($"deck.element.{kind}", ordinal);
    }

    private static string Kind(PulseOffice.Document.Embedding.EmbeddedObject content) => content switch
    {
        PulseOffice.Charts.ChartDefinition => "chart",
        PulseOffice.Document.Embedding.DataTableObject => "table",
        PulseOffice.Drawing.Assets.RasterImageObject or PulseOffice.Drawing.Assets.VectorGraphicObject => "picture",
        PulseOffice.Drawing.Shapes.ShapeGroupObject => "group",
        PulseOffice.Drawing.Shapes.ShapeObject or PulseOffice.Drawing.Shapes.ConnectorObject
            or PulseOffice.Drawing.Freeform.FreeformObject or PulseOffice.Drawing.Fontwork.FontworkObject => "shape",
        _ => "object",
    };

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
