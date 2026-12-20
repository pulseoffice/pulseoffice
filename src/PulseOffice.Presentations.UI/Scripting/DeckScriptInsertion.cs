using PulseOffice.Charts;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckScriptInsertion
{
    Func<DeckTarget, Slide, SlideElement> InsertImage(string path);

    Func<DeckTarget, Slide, SlideElement> InsertMedia(string path);

    Func<DeckTarget, Slide, SlideElement> InsertChart(string path, string kind);
}

public sealed class DeckScriptInsertion(
    IDeckScriptArguments arguments,
    PulseOffice.Scripting.IScriptInsertableFiles files,
    IDeckImagePlacement images,
    IDeckFileInsertion insertion,
    IDelimitedChartData chartData) : IDeckScriptInsertion
{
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

    public Func<DeckTarget, Slide, SlideElement> InsertMedia(string path)
    {
        var file = files.Media(path);
        return (target, slide) =>
            insertion.PlaceMedia(target, slide, file.Name, PulseOffice.UI.Controls.Objects.MediaTypes.Of(file.Name), file.Data);
    }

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
