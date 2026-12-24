using PulseOffice.Drawing.Assets;
using PulseOffice.Presentations.UI.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI.Tests;

internal sealed class DeckFacadeFactory
{
    private sealed class Reviewer : PulseOffice.Foundation.Identity.IUserIdentity
    {
        public string Name => "Revisore";

        public string Initials => "R";
    }

    private sealed class FixedImageFiles : IRasterImageFiles
    {
        public IReadOnlyList<string> ReadableExtensions => [".png"];

        public (int Width, int Height)? PixelSize(byte[] bytes) => bytes is [0x89, 0x50, 0x4E, 0x47, ..] ? (40, 30) : null;

        public string MediaTypeOf(string fileName) => "image/png";

        public Task<RasterSource?> PickAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<string?> SaveAsync(RasterImageObject raster, string suggestedName, CancellationToken ct) => throw new NotSupportedException();

        public RasterImageObject Replace(RasterImageObject raster, RasterSource source) => throw new NotSupportedException();

        public CompressionResult Compress(RasterImageObject raster, int maximumEdge, int jpegQuality, bool discardCrop = false) => throw new NotSupportedException();

        public Task<CompressionResult?> CompressAsync(RasterImageObject raster, CancellationToken ct) => throw new NotSupportedException();
    }

    public DeckFacade Create(IScriptDispatcher dispatcher, IActiveDeckContext context, PulseOffice.Scripting.IScriptExecutionPermissions permissions)
    {
        var images = new FixedImageFiles();
        var arguments = new DeckScriptArguments();
        var describer = new PulseOffice.Exchange.Description.ContentDescriber();
        return new DeckFacade(dispatcher, context, describer, new Reviewer(), arguments,
            new DeckMasterEditing(arguments),
            new DeckTableEditing(arguments, describer,
                new PulseOffice.Document.Embedding.TableStructure(new PulseOffice.Document.Tables.TableSpans(), new PulseOffice.Document.Tables.ColumnWidths()),
                new DeckTableLooks(), new DeckTableStyleOptions(), new PulseOffice.Document.Tables.TableStylePresets()),
            new DeckScriptInsertion(arguments, new PulseOffice.Scripting.ScriptInsertableFiles(new PulseOffice.Scripting.ScriptFileReader(permissions)),
                new DeckImagePlacement(images, new ImageExtents()),
                new DeckFileInsertion(context, images, null!),
                new PulseOffice.Charts.DelimitedChartData(new PulseOffice.Foundation.Text.DelimitedText()), new PulseOffice.Presentations.FreeAreaPlacement()),
            new MediaStarts(),
            new DeckRangeLinks(null!, new PulseOffice.Exchange.CellGridConversions(), new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)),
            new PulseOffice.Exchange.Description.RangeLinkDescriber(),
            new SlideSections(),
            new AnimationParagraphGrouping(),
            new DeckElementDescription(describer, new MediaStarts()),
            new DeckOverviewDescription(describer));
    }
}
