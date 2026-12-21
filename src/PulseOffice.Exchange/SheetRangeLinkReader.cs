using PulseOffice.Document.Embedding;

namespace PulseOffice.Exchange;

public enum RangeLinkForm { Table, Picture }

public sealed record LinkedRange(string Id, SheetRangeLink Link, RangeLinkForm Form);

public sealed record RangeLinkReading(LinkedRange Range, string Digest)
{
    public CellRangeContent? Grid { get; init; }

    public ExchangeRepresentation? Picture { get; init; }

    public SheetRangeLink Link => Range.Link with { Digest = Digest };

    public bool IsNew => Range.Link.Digest != Digest;
}

public interface ISheetRangeLinkReader
{
    IReadOnlyList<string> Extensions { get; }

    string? Stamp(string source);

    Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> ranges, CancellationToken ct);
}

public interface IRangeDigests
{
    string Of(CellRangeContent grid);

    string Of(ExchangeRepresentation picture);
}
