using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Documents.Layout.Flow;

public interface IShapeStorySizes
{
    bool Settle(TextDocument document, DocumentLayout layout);
}

public sealed class ShapeStorySizes : IShapeStorySizes
{
    private const int Tolerance = 1;

    public bool Settle(TextDocument document, DocumentLayout layout)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(layout);
        var settled = false;
        foreach (var box in layout.Pages.SelectMany(page => page.Objects))
        {
            if (document.Objects.Find(box.ObjectId) is not { } item || !Resizes(item)) continue;
            if (Turned(item))
            {
                if (box.Layer == ObjectLayer.Inline) continue;
                var width = Twip.FromPoints(box.Bounds.Width);
                if (Math.Abs(width.Value - item.Size.Width.Value) <= Tolerance) continue;
                item.Size = new DocumentSize(width, item.Size.Height);
                settled = true;
                continue;
            }
            if (box.Layer == ObjectLayer.Inline && box.FittedHeight is null) continue;
            var height = Twip.FromPoints(box.Layer == ObjectLayer.Inline ? box.FittedHeight!.Value : box.Bounds.Height);
            if (Math.Abs(height.Value - item.Size.Height.Value) <= Tolerance) continue;
            item.Size = new DocumentSize(item.Size.Width, height);
            settled = true;
        }
        return settled;
    }

    private bool Turned(AnchoredObject item) =>
        item.Content is EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject shape } && shape.Style.Text.Layout.FlowDegrees != 0;

    private bool Resizes(AnchoredObject item) =>
        item.Content is EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Dimension: null, Style.Text.Autofit: PulseOffice.Text.Rich.TextAutofit.ResizeShape } shape, Story: { } story }
        && shape.Shape != PulseOffice.Drawing.Shapes.ShapeKind.Line
        && story.Blocks.Count > 0;
}
