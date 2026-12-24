using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Presentations.UI.ObjectFormatting;

public sealed class DeckTextFormatTarget(DeckTarget target, Slide slide, string id, IFormatEditRounds rounds, ITextCatalog texts)
    : DeckFormatTarget(target, slide, id, rounds, texts), ILabelledFormatTarget, IBackdropFormatTarget, IPlacedOnScreenFormatTarget
{
    private readonly ShapeStyle _bare = ShapeStyle.Default with { Fill = ShapeFill.None, Line = ShapeLine.None };

    public ObjectPlace? Place => OnScreen();

    public override EmbeddedObject? Content => Element is TextElement text ? Look(text) : null;

    public override void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Element is not TextElement text) return;
        var changed = change(Look(text));
        var style = changed switch
        {
            ShapeObject shape => shape.Style,
            FreeformObject freeform => freeform.Style,
            _ => null,
        };
        if (style is null) return;
        var kind = changed is ShapeObject reshaped ? reshaped.Shape : text.Backdrop?.Shape ?? ShapeKind.Rectangle;
        var backdrop = Paints(style) ? new TextBackdrop(kind, style with { Text = ShapeTextStyle.Default }) { Outline = text.Backdrop?.Outline } : null;
        Replace(field, text with { Backdrop = backdrop }, "deck.action.shapeStyle");
    }

    public bool HasName => false;

    public ObjectLabels Labels => Element is TextElement text ? new ObjectLabels(null, text.Title, text.Description) : new ObjectLabels(null, null, null);

    public void ChangeLabels(string field, ObjectLabels labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        if (Element is TextElement text)
            Replace(field, text with { Title = Blank(labels.Title), Description = Blank(labels.Description) }, "deck.action.altText");
    }

    private string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private EmbeddedObject Look(TextElement text) =>
        text.Backdrop?.AsDrawing(text.Id) ?? new ShapeObject { Id = text.Id, Shape = ShapeKind.Rectangle, Style = _bare };

    private bool Paints(ShapeStyle style) =>
        style.Fill.IsVisible || style.Line.Dash is not ShapeStrokeStyle.None || style.Shadow.Enabled || style.Glow.Enabled
        || style.SoftEdge.Value > 0 || style.Bevel.Enabled || style.Extrusion.Enabled || style.InnerShadow.Enabled || style.Reflection.Enabled;
}
