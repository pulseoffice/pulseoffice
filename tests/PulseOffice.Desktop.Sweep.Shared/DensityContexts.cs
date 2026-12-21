using Avalonia.Threading;
using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Desktop.Tests;

internal interface IDensityContext
{
    string Name { get; }

    IReadOnlySet<string> Modules { get; }

    void Arrange(SweepStage stage);
}

internal sealed class PlainContext : IDensityContext
{
    public string Name => "typical";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets", "documents", "presentations" };

    public void Arrange(SweepStage stage)
    {
    }
}

internal sealed class ObjectContext(string name, Func<EmbeddedObject> content, params string[] modules) : IDensityContext
{
    public string Name => name;

    public IReadOnlySet<string> Modules { get; } = modules.ToHashSet();

    public void Arrange(SweepStage stage)
    {
        var size = new DocumentSize(Twip.FromCentimeters(6), Twip.FromCentimeters(4));
        switch (stage.Workspace.Active!.Module)
        {
            case ModuleKind.Sheets:
                stage.Service<ISheetImageInsertion>().InsertObject(content(), size, "sweep");
                break;
            case ModuleKind.Documents:
                var editor = stage.Service<Documents.UI.IActiveFolioContext>().Target!.Editor;
                var id = editor.Document.NextId("o");
                editor.Insert((documents, at) => documents.InsertObject(editor.Document, editor.History,
                    new AnchoredObject(id, new AsCharacterAnchor(at.ParagraphId), new EmbeddedContent(content()), size), at), "insert");
                editor.SelectObject(id);
                break;
            default:
                var deck = stage.Service<Presentations.UI.IActiveDeckContext>().Target!;
                var element = new ObjectElement
                {
                    Id = deck.Deck.NextId(),
                    Content = content(),
                    Bounds = new DocumentRect(Twip.FromCentimeters(3), Twip.FromCentimeters(3), size.Width, size.Height),
                };
                deck.Actions.InsertElement(deck.CurrentSlide()!, element);
                deck.Select([element]);
                break;
        }
    }
}

internal sealed class MediaContext : IDensityContext
{
    public string Name => "media";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "presentations" };

    public void Arrange(SweepStage stage)
    {
        var deck = stage.Service<Presentations.UI.IActiveDeckContext>().Target!;
        var element = new MediaElement
        {
            Id = deck.Deck.NextId(),
            Kind = MediaKind.Video,
            Data = [0],
            MimeType = "video/mp4",
            FileName = "sweep.mp4",
            Bounds = new DocumentRect(Twip.FromCentimeters(3), Twip.FromCentimeters(3), Twip.FromCentimeters(6), Twip.FromCentimeters(4)),
        };
        deck.Actions.InsertElement(deck.CurrentSlide()!, element);
        deck.Select([element]);
    }
}

internal sealed class FolioTableContext : IDensityContext
{
    public string Name => "table";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "documents" };

    public void Arrange(SweepStage stage)
    {
        var editor = stage.Service<Documents.UI.IActiveFolioContext>().Target!.Editor;
        editor.Insert((writer, at) => writer.InsertTable(editor.Document, editor.History, at, 2, 2), "insert-table");
        var table = editor.Document.Body.Blocks.OfType<Documents.Blocks.TableBlock>().Single();
        var paragraph = (Documents.Blocks.ParagraphBlock)table.Rows[0].Cells[0].Content.Blocks[0];
        var caret = new Documents.Editing.DocumentPosition(paragraph.Id, 0);
        editor.Select(caret, caret);
    }
}

internal sealed class LedgerTableContext : IDensityContext
{
    public string Name => "table";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets" };

    public void Arrange(SweepStage stage)
    {
        var context = stage.Service<IActiveSheetContext>();
        var table = new Sheets.DatabaseRange { Name = "T", SheetIndex = 0, Range = new CellRange(CellAddress.First, new CellAddress(3, 0)), HasHeader = true };
        context.Workbook!.DatabaseRanges.Define(table);
        context.RequestRefresh();
    }
}

internal sealed class PivotContext(bool slicer) : IDensityContext
{
    private static readonly string[] Regions = ["Nord", "Sud", "Est"];

    public string Name => slicer ? "slicer" : "pivot";

    public IReadOnlySet<string> Modules { get; } = new HashSet<string> { "sheets" };

    public void Arrange(SweepStage stage)
    {
        var context = stage.Service<IActiveSheetContext>();
        var sheet = context.Workbook!.Sheets[context.SheetIndex];
        sheet.SetValue(new CellAddress(0, 5), CellValue.Text("Regione"));
        sheet.SetValue(new CellAddress(0, 6), CellValue.Text("Importo"));
        for (var row = 0; row < Regions.Length; row++)
        {
            sheet.SetValue(new CellAddress(row + 1, 5), CellValue.Text(Regions[row]));
            sheet.SetValue(new CellAddress(row + 1, 6), CellValue.Number(row + 1));
        }
        Assert.True(stage.Service<IPivotCoordinator>().Apply(context.Workbook, new PivotDefinition
        {
            Id = "p",
            Name = "P",
            SourceSheet = sheet.Name,
            SourceRange = new CellRange(new CellAddress(0, 5), new CellAddress(3, 6)),
            Destination = new CellAddress(0, 8),
            DestinationSheet = sheet.Name,
            Fields =
            [
                new PivotField { SourceName = "Regione", SourceColumnIndex = 0, Area = PivotArea.Row },
                new PivotField { SourceName = "Importo", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        }, new PivotLabels("Totale", "Totale {0}")).Succeeded);
        context.SelectRange(new CellRange(new CellAddress(1, 8), new CellAddress(1, 8)));
        Dispatcher.UIThread.RunJobs();
        if (!slicer) return;
        var actions = stage.Service<Sheets.UI.Slicers.ILedgerSlicerActions>();
        var source = actions.SourceUnderCursor()!;
        Assert.Null(actions.Insert(source, [source.Fields.Single(field => field.Label == "Regione")], timeline: false));
        context.SelectObjects([sheet.Objects.Last()]);
    }
}

internal static class DensityContexts
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    public static IReadOnlyList<IDensityContext> All { get; } =
    [
        new PlainContext(),
        new ObjectContext("object", () => new Drawing.Shapes.ShapeObject { Id = NewId(), Shape = Drawing.Shapes.ShapeKind.Rectangle }, "sheets", "documents", "presentations"),
        new ObjectContext("picture", () => new RasterImageObject { Id = NewId(), Data = Pixel, MediaType = "image/png", PixelWidth = 1, PixelHeight = 1 }, "sheets", "documents", "presentations"),
        new ObjectContext("chart", () => new ChartDefinition
        {
            Id = NewId(),
            Type = ChartType.Column,
            SourceSheet = "Sheet1",
            SourceRange = "A1:B3",
            ChartTitle = "Vendite",
            InlineData = new ChartData(["Gen", "Feb"], [new ChartSeries("Vendite", [12, 30])]),
        }, "sheets", "documents", "presentations"),
        new ObjectContext("table", () => new DataTableObject
        {
            Id = NewId(),
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot
            {
                Columns = [new DataColumn("A", DataValueKind.Text), new DataColumn("B", DataValueKind.Text)],
                Rows = [["uno", "due"], ["tre", "quattro"]],
            },
        }, "presentations"),
        new MediaContext(),
        new FolioTableContext(),
        new LedgerTableContext(),
        new PivotContext(slicer: false),
        new PivotContext(slicer: true),
    ];

    private static string NewId() => Guid.NewGuid().ToString("N");
}
