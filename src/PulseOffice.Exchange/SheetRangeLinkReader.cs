using PulseOffice.Document.Embedding;

namespace PulseOffice.Exchange;

public interface ISheetRangeLinkReader
{
    IReadOnlyList<string> Extensions { get; }

    Task<CellRangeContent?> ReadAsync(SheetRangeLink link, CancellationToken ct);
}
