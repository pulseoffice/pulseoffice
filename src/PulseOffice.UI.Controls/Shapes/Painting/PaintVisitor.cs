using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.UI.Controls.Shapes.Painting;

public sealed record DrawingPainters(
    IShapeRenderer Shapes,
    FreeformPainter Freeform,
    VectorPainter Vector,
    RasterPainter Raster,
    ConnectorPainter Connector,
    GroupPainter Group,
    ScenePainter Scene);

public sealed class PaintVisitor(
    DrawingContext context, Rect bounds, DrawingPainters painters, IDrawingObjectRenderer renderer, ShapeSurroundings backdrop)
    : DrawingObjectVisitor<bool>
{
    public override bool VisitShape(ShapeObject shape)
    {
        painters.Shapes.Render(context, shape, bounds, backdrop);
        return true;
    }

    public override bool VisitFreeform(FreeformObject freeform)
    {
        painters.Freeform.Paint(context, freeform, bounds, backdrop);
        return true;
    }

    public override bool VisitVector(VectorGraphicObject vector)
    {
        if (backdrop.Part is not ShapePart.Whole) return true;
        painters.Vector.Paint(context, vector, bounds);
        return true;
    }

    public override bool VisitRaster(RasterImageObject raster)
    {
        if (backdrop.Part is not ShapePart.Whole) return true;
        if (!raster.IsFramed || raster.Data.IsEmpty)
        {
            painters.Raster.Paint(context, raster, bounds);
            return true;
        }

        var plain = raster.Filter == ImageFilter.None && raster.Duotone is null && raster.Tone.IsNeutral && !painters.Raster.IsAnimated(raster);
        if (plain && System.Runtime.InteropServices.MemoryMarshal.TryGetArray(raster.Data, out var segment) && segment.Offset == 0 && segment.Array!.Length == raster.Data.Length)
        {
            painters.Shapes.Render(context, Framed(raster, raster.Frame with { Fill = Picture(raster, segment.Array) }), bounds, backdrop);
            return true;
        }

        painters.Shapes.Render(context, Framed(raster, raster.Frame with { Line = ShapeLine.None }), bounds, backdrop);
        painters.Raster.Paint(context, raster, bounds);
        painters.Shapes.Render(context, Framed(raster, RasterImageObject.Unframed with { Line = raster.Frame.Line }), bounds, backdrop);
        return true;
    }

    private ShapeObject Framed(RasterImageObject raster, ShapeStyle style) => new() { Id = raster.Id, Shape = raster.Clip, Style = style };

    private ShapeFill Picture(RasterImageObject raster, byte[] data) => ShapeFill.Default with
    {
        Kind = ShapeFillKind.Bitmap,
        Bitmap = new ShapeBitmap
        {
            Data = data,
            MediaType = raster.MediaType,
            CropLeft = raster.Crop.Left,
            CropTop = raster.Crop.Top,
            CropRight = raster.Crop.Right,
            CropBottom = raster.Crop.Bottom,
        },
    };

    public override bool VisitConnector(ConnectorObject connector)
    {
        if (backdrop.Part is not ShapePart.Whole) return true;
        painters.Connector.Paint(context, connector, bounds);
        return true;
    }

    public override bool VisitGroup(ShapeGroupObject group)
    {
        painters.Group.Paint(context, group, bounds, renderer, backdrop);
        return true;
    }

    public override bool VisitScene(PulseOffice.Drawing.Scenes.Scene3DObject scene)
    {
        if (backdrop.Part is not ShapePart.Whole) return true;
        painters.Scene.Paint(context, scene, bounds);
        return true;
    }

    protected override bool Otherwise(EmbeddedObject content) => false;
}
