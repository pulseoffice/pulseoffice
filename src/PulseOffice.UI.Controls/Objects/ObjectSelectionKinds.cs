using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Objects;

public interface IObjectSelectionKinds
{
    SelectionKind KindOf(EmbeddedObject? content);
}

public sealed class ObjectSelectionKinds : IObjectSelectionKinds
{
    public SelectionKind KindOf(EmbeddedObject? content) => content switch
    {
        null => SelectionKind.None,
        RasterImageObject or VectorGraphicObject => SelectionKind.Image,
        ChartDefinition => SelectionKind.Chart,
        DataTableObject => SelectionKind.Table | SelectionKind.Shape,
        PulseOffice.Document.Slicers.DataFilterObject => SelectionKind.Slicer,
        _ => SelectionKind.Shape,
    };
}
