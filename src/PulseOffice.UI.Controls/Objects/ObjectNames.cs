using PulseOffice.Document.Embedding;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Objects;

public interface IObjectNames
{
    string Kind(EmbeddedObject content);

    string Numbered(EmbeddedObject content, IEnumerable<EmbeddedObject> inOrder);

    string Readable(EmbeddedObject content, IEnumerable<EmbeddedObject> inOrder);
}

public sealed class ObjectNames(ITextCatalog texts) : IObjectNames
{
    public string Kind(EmbeddedObject content) => content switch
    {
        PulseOffice.Charts.ChartDefinition => "chart",
        DataTableObject => "table",
        PulseOffice.Drawing.Assets.RasterImageObject or PulseOffice.Drawing.Assets.VectorGraphicObject => "picture",
        PulseOffice.Drawing.Shapes.ShapeGroupObject => "group",
        PulseOffice.Drawing.Shapes.ShapeObject or PulseOffice.Drawing.Shapes.ConnectorObject
            or PulseOffice.Drawing.Freeform.FreeformObject or PulseOffice.Drawing.Fontwork.FontworkObject => "shape",
        _ => "object",
    };

    public string Numbered(EmbeddedObject content, IEnumerable<EmbeddedObject> inOrder)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(inOrder);
        var kind = Kind(content);
        var ordinal = inOrder.Where(other => Kind(other) == kind).TakeWhile(other => !ReferenceEquals(other, content)).Count() + 1;
        return texts.Format($"deck.element.{kind}", ordinal);
    }

    public string Readable(EmbeddedObject content, IEnumerable<EmbeddedObject> inOrder)
    {
        ArgumentNullException.ThrowIfNull(content);
        return content.Title is { Length: > 0 } title ? title
            : content.Name is { Length: > 0 } name ? name
            : Numbered(content, inOrder);
    }
}
