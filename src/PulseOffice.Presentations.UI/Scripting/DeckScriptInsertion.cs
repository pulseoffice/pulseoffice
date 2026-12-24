using PulseOffice.Charts;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckScriptInsertion
{
    Func<DeckTarget, Slide, SlideElement> InsertImage(string path);

    PulseOffice.Scripting.ScriptFile Media(string path);

    Task<MediaLook?> LookAsync(Presentation deck, PulseOffice.Scripting.ScriptFile media);

    Func<DeckTarget, Slide, SlideElement> InsertMedia(PulseOffice.Scripting.ScriptFile media, MediaLook? look);

    Func<DeckTarget, Slide, SlideElement> InsertChart(string path, string kind);

    Func<DeckTarget, Slide, SlideElement> InsertTable(double rows, double columns);

    Func<DeckTarget, Slide, SlideElement> AddTextBox(string text, double leftCm, double topCm, double widthCm, double heightCm);

    Func<DeckTarget, Slide, SlideElement> AddShape(string kind, double leftCm, double topCm, double widthCm, double heightCm);
}

public sealed class DeckScriptInsertion(
    IDeckScriptArguments arguments,
    PulseOffice.Scripting.IScriptInsertableFiles files,
    IDeckImagePlacement images,
    IDeckFileInsertion insertion,
    IDelimitedChartData chartData,
    IFreeAreaPlacement placement) : IDeckScriptInsertion
{
    private const int MostTableRows = 75;
    private const int MostTableColumns = 75;
    private const double TableWidthCm = 16;
    private const double TextBoxFontSize = 18;
    private const double LargestCentimetres = 1000;

    public Func<DeckTarget, Slide, SlideElement> InsertTable(double rows, double columns)
    {
        var rowCount = arguments.Whole(rows, nameof(rows), MostTableRows);
        var columnCount = arguments.Whole(columns, nameof(columns), MostTableColumns);
        return (target, slide) =>
        {
            var id = Guid.NewGuid().ToString("N");
            var table = new PulseOffice.Document.Embedding.DataTableObject
            {
                Id = id,
                Query = new PulseOffice.Document.Embedding.DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new PulseOffice.Document.Embedding.DataSnapshot
                {
                    Columns = [.. Enumerable.Range(0, columnCount).Select(_ => new PulseOffice.Document.Embedding.DataColumn(string.Empty, PulseOffice.Document.Embedding.DataValueKind.Text))],
                    Rows = [.. Enumerable.Range(0, rowCount - 1).Select(_ => (IReadOnlyList<object?>)[.. Enumerable.Repeat<object?>(string.Empty, columnCount)])],
                },
                Layout = PulseOffice.Document.Embedding.TableLayout.EvenColumns(columnCount),
            };
            var size = new DocumentSize(Twip.FromCentimeters(TableWidthCm), new Twip((int)Math.Round(PulseOffice.Document.Embedding.TableMetrics.TotalHeight(table) * 20)));
            var element = new ObjectElement { Id = id, Bounds = Free(target, slide, size), ZOrder = slide.Elements.Count, Content = table };
            target.Actions.InsertObject(slide, element);
            return element;
        };
    }

    public Func<DeckTarget, Slide, SlideElement> AddTextBox(string text, double leftCm, double topCm, double widthCm, double heightCm)
    {
        var bounds = Bounds(leftCm, topCm, widthCm, heightCm);
        var lines = (text ?? string.Empty).ReplaceLineEndings("\n").Split('\n');
        return (target, slide) =>
        {
            var element = new TextElement
            {
                Id = Guid.NewGuid().ToString("N"),
                Bounds = bounds,
                ZOrder = slide.Elements.Count,
                Text = new RichText(PlaceholderRole.Free, [.. lines.Select(line => new TextParagraph(line) { FontSize = TextBoxFontSize })])
                {
                    Frame = TextFrame.Default with { Autofit = TextAutofit.ResizeShape },
                },
            };
            target.Actions.InsertElement(slide, element);
            return element;
        };
    }

    public Func<DeckTarget, Slide, SlideElement> AddShape(string kind, double leftCm, double topCm, double widthCm, double heightCm)
    {
        var shape = arguments.Parse<ShapeKind>(kind, nameof(kind));
        var bounds = Bounds(leftCm, topCm, widthCm, heightCm);
        return (target, slide) =>
        {
            var id = Guid.NewGuid().ToString("N");
            var element = new ObjectElement { Id = id, Bounds = bounds, ZOrder = slide.Elements.Count, Content = new ShapeObject { Id = id, Shape = shape } };
            target.Actions.InsertObject(slide, element);
            return element;
        };
    }

    private DocumentRect Free(DeckTarget target, Slide slide, DocumentSize size) =>
        placement.Place(new DocumentSize(target.Deck.Size.Width, target.Deck.Size.Height), size, slide.Elements.Select(element => element.Bounds));

    private DocumentRect Bounds(double leftCm, double topCm, double widthCm, double heightCm) =>
        new(Twip.FromCentimeters(Length(leftCm, nameof(leftCm), 0)), Twip.FromCentimeters(Length(topCm, nameof(topCm), 0)),
            Twip.FromCentimeters(Length(widthCm, nameof(widthCm), 0.01)), Twip.FromCentimeters(Length(heightCm, nameof(heightCm), 0.01)));

    private double Length(double value, string name, double least) =>
        double.IsFinite(value) && value >= least && value <= LargestCentimetres
            ? value
            : throw new ArgumentOutOfRangeException(name, $"{name} must be between {least.ToString(System.Globalization.CultureInfo.InvariantCulture)} and {LargestCentimetres.ToString(System.Globalization.CultureInfo.InvariantCulture)} centimetres.");

    public Func<DeckTarget, Slide, SlideElement> InsertImage(string path)
    {
        var file = files.Image(path);
        return (target, slide) =>
        {
            var element = images.Element(target.Deck, slide, file.Data, file.Name)
                ?? throw new ArgumentException($"'{file.Path}' is not an image that can be read.", nameof(path));
            target.Actions.InsertObject(slide, element);
            return element;
        };
    }

    public PulseOffice.Scripting.ScriptFile Media(string path) => files.Media(path);

    public Task<MediaLook?> LookAsync(Presentation deck, PulseOffice.Scripting.ScriptFile media) =>
        insertion.LookAsync(deck, media.Name, PulseOffice.UI.Controls.Objects.MediaTypes.Of(media.Name), media.Data);

    public Func<DeckTarget, Slide, SlideElement> InsertMedia(PulseOffice.Scripting.ScriptFile media, MediaLook? look) =>
        (target, slide) => insertion.PlaceMedia(target, slide, media.Name, PulseOffice.UI.Controls.Objects.MediaTypes.Of(media.Name), media.Data, look);

    public Func<DeckTarget, Slide, SlideElement> InsertChart(string path, string kind)
    {
        var type = arguments.Parse<ChartType>(kind, nameof(kind));
        var file = files.ChartData(path);
        var data = chartData.Read(file.Data, file.Name, file.Path);
        return (target, slide) =>
        {
            var width = Twip.FromCentimeters(14);
            var height = Twip.FromCentimeters(9);
            var id = Guid.NewGuid().ToString("N");
            var element = new ObjectElement
            {
                Id = id,
                Bounds = new DocumentRect(new Twip((target.Deck.Size.Width.Value - width.Value) / 2), new Twip((target.Deck.Size.Height.Value - height.Value) / 2), width, height),
                ZOrder = slide.Elements.Count,
                Content = new ChartDefinition { Id = id, Type = type, SourceSheet = string.Empty, SourceRange = string.Empty, InlineData = data },
            };
            target.Actions.InsertObject(slide, element);
            return element;
        };
    }
}
