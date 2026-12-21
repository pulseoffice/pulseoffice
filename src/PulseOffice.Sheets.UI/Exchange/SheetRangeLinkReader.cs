using System.Globalization;
using Microsoft.Extensions.Logging;
using PulseOffice.Exchange;
using PulseOffice.Formats;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;

namespace PulseOffice.Sheets.UI.Exchange;

public sealed class SheetRangeLinkReader(
    ISpreadsheetFormatRegistry formats,
    ISheetRangeCapture ranges,
    ISheetRangePicture pictures,
    IRangeDigests digests,
    ICalculationEngineFactory engines,
    Shell.IDocumentWorkspace workspace,
    ILogger<SheetRangeLinkReader> logger) : ISheetRangeLinkReader
{
    public IReadOnlyList<string> Extensions => [.. formats.ReadableFormats.SelectMany(format => format.Extensions).Distinct(StringComparer.OrdinalIgnoreCase)];

    public string? Stamp(string source)
    {
        if (OpenDocument(source) is { } open)
            return "open:" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(open.History.StatePoint).ToString(CultureInfo.InvariantCulture);
        try
        {
            var file = new FileInfo(source);
            return file.Exists ? string.Create(CultureInfo.InvariantCulture, $"file:{file.LastWriteTimeUtc.Ticks}:{file.Length}") : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> ranges, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var readings = new List<RangeLinkReading>();
        foreach (var group in ranges.Where(range => range.Link.IsComplete).GroupBy(range => range.Link.Source, StringComparer.Ordinal))
        {
            var wanted = group.ToList();
            if (OpenDocument(group.Key) is { Model: Workbook live } open)
            {
                var captured = wanted.Select(range => Captured(live, (open.View as LedgerView)?.Engine, range)).OfType<Capture>().ToList();
                readings.AddRange(await Task.Run(() => Read(captured), ct).ConfigureAwait(true));
            }
            else readings.AddRange(await Task.Run(() => FromFile(group.Key, wanted, ct), ct).ConfigureAwait(true));
        }
        return readings;
    }

    private sealed record Capture(LinkedRange Range, CellRangeContent? Grid, ExchangeRepresentation? Picture);

    private List<RangeLinkReading> FromFile(string path, List<LinkedRange> wanted, CancellationToken ct)
    {
        try
        {
            if (!File.Exists(path) || formats.ReaderFor(path) is null) return [];
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            if (formats.Read(path, stream).Value is not { } workbook) return [];
            var engine = engines.Create(workbook);
            engine.RecalculateAllObserving(ct);
            return Read([.. wanted.Select(range => Captured(workbook, engine, range)).OfType<Capture>()]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            logger.LogWarning(ex, "A linked spreadsheet could not be read");
            return [];
        }
    }

    private Capture? Captured(Workbook workbook, CalculationEngine? engine, LinkedRange wanted)
    {
        if (!CellRange.TryParseA1(wanted.Link.Range, out var range)
            || workbook.Sheets.FirstOrDefault(sheet => string.Equals(sheet.Name, wanted.Link.Sheet, StringComparison.OrdinalIgnoreCase)) is not { } sheet) return null;
        return wanted.Form == RangeLinkForm.Picture
            ? pictures.Vector(workbook, sheet, range, engine) is { } picture ? new Capture(wanted, null, picture) : null
            : new Capture(wanted, ranges.Grid(workbook, sheet, range) with { Source = wanted.Link }, null);
    }

    private List<RangeLinkReading> Read(IEnumerable<Capture> captures) =>
    [
        .. captures.Where(capture => capture.Picture is not { Data.IsEmpty: true })
            .Select(capture => new RangeLinkReading(capture.Range, capture.Picture is { } picture ? digests.Of(picture) : digests.Of(capture.Grid!))
            {
                Grid = capture.Grid,
                Picture = capture.Picture,
            }),
    ];

    private Shell.OpenDocument? OpenDocument(string path) =>
        path.Length == 0 ? null : workspace.Documents.FirstOrDefault(document => document.Path is { } open && document.Model is Workbook && SamePath(open, path));

    private bool SamePath(string first, string second)
    {
        try { return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.Ordinal); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }
}
