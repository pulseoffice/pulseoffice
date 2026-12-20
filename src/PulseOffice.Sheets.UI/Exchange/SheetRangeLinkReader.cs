using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Formats;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.Exchange;

public sealed class SheetRangeLinkReader(ISpreadsheetFormatRegistry formats, ISheetRangeCapture ranges, Shell.IDocumentWorkspace workspace) : ISheetRangeLinkReader
{
    public IReadOnlyList<string> Extensions => [.. formats.ReadableFormats.SelectMany(format => format.Extensions).Distinct(StringComparer.OrdinalIgnoreCase)];

    public async Task<CellRangeContent?> ReadAsync(SheetRangeLink link, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!link.IsComplete || !CellRange.TryParseA1(link.Range, out var range)) return null;
        var workbook = Open(link.Source) ?? await ReadAsync(link.Source, ct).ConfigureAwait(true);
        if (workbook?.Sheets.FirstOrDefault(sheet => string.Equals(sheet.Name, link.Sheet, StringComparison.OrdinalIgnoreCase)) is not { } sheet) return null;
        return ranges.Grid(workbook, sheet, range) with { Source = link };
    }

    private Workbook? Open(string path) =>
        workspace.Documents.FirstOrDefault(document => document.Path is { } open && string.Equals(Path.GetFullPath(open), Path.GetFullPath(path), StringComparison.Ordinal))?.Model as Workbook;

    private async Task<Workbook?> ReadAsync(string path, CancellationToken ct)
    {
        if (!File.Exists(path) || formats.ReaderFor(path) is null) return null;
        var data = await File.ReadAllBytesAsync(path, ct).ConfigureAwait(true);
        using var stream = new MemoryStream(data);
        return formats.Read(path, stream).Value;
    }
}
