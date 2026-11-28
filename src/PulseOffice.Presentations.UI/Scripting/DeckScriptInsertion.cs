using System.Globalization;
using PulseOffice.Charts;
using PulseOffice.Foundation.Text;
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
    PulseOffice.Scripting.IScriptFileReader files,
    IDeckImagePlacement images,
    IDeckFileInsertion insertion,
    IDelimitedText delimited) : IDeckScriptInsertion
{
    private const long LargestImageBytes = 64L * 1024 * 1024;

    private const long LargestMediaBytes = 512L * 1024 * 1024;

    private const long LargestChartDataBytes = 4L * 1024 * 1024;

    private readonly IReadOnlySet<string> _imageExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".svg",
    };

    private readonly IReadOnlySet<string> _mediaExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac", ".mp4", ".mov", ".m4v", ".webm", ".avi", ".mkv",
    };

    private readonly IReadOnlySet<string> _chartDataExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".csv", ".tsv", ".txt" };

    public Func<DeckTarget, Slide, SlideElement> InsertImage(string path)
    {
        var file = files.Read(path, _imageExtensions, LargestImageBytes);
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
        var file = files.Read(path, _mediaExtensions, LargestMediaBytes);
        return (target, slide) =>
            insertion.PlaceMedia(target, slide, file.Name, PulseOffice.UI.Controls.Objects.MediaTypes.Of(file.Name), file.Data);
    }

    public Func<DeckTarget, Slide, SlideElement> InsertChart(string path, string kind)
    {
        var type = arguments.Parse<ChartType>(kind, nameof(kind));
        var file = files.Read(path, _chartDataExtensions, LargestChartDataBytes);
        var data = ChartValues(file);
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

    private ChartData ChartValues(PulseOffice.Scripting.ScriptFile file)
    {
        var text = System.Text.Encoding.UTF8.GetString(file.Data).TrimStart('﻿');
        var separator = string.Equals(Path.GetExtension(file.Name), ".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' : delimited.GuessSeparator(text) ?? ',';
        using var reader = new StringReader(text);
        var lines = delimited.Read(reader, new DelimitedFormat { Separator = separator })
            .Where(line => line.Any(cell => cell.Trim().Length > 0))
            .ToList();
        if (lines.Count < 2 || lines[0].Count < 2)
            throw new ArgumentException($"'{file.Path}' needs a header line and at least one data line, with categories in the first column and one column per series.", "path");
        var names = lines[0].Skip(1).Select(name => name.Trim()).ToList();
        var series = names.Select((name, index) => new ChartSeries(name, [.. lines.Skip(1).Select((line, row) => Value(line, index + 1, row + 2, file.Path))])).ToList();
        return new ChartData([.. lines.Skip(1).Select(line => line[0].Trim())], series);
    }

    private double Value(IReadOnlyList<string> line, int column, int row, string path)
    {
        var cell = column < line.Count ? line[column].Trim() : string.Empty;
        if (cell.Length == 0) return double.NaN;
        return double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new ArgumentException($"Line {row}, column {column + 1} of '{path}' is '{cell}', not a number with a decimal point.", "path");
    }
}
