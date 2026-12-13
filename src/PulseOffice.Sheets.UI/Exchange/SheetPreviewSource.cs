using PulseOffice.Formats;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Embedding;

namespace PulseOffice.Sheets.UI.Exchange;

public sealed class SheetPreviewSource(ISpreadsheetFormatRegistry formats, ISheetRangeCapture ranges, ISheetObjectFactory objects) : IPackagedPreviewSource
{
    private const int MostRows = 200;
    private const int MostColumns = 50;

    public bool Reads(string fileName) => formats.ReaderFor(fileName) is not null;

    public PackagedPicture? Preview(string fileName, ReadOnlyMemory<byte> data)
    {
        using var stream = new MemoryStream(data.ToArray());
        if (formats.Read(fileName, stream).Value is not { } workbook || workbook.Sheets.FirstOrDefault(sheet => !sheet.IsHidden) is not { } shown) return null;
        return objects.Picture(ranges.Grid(workbook, shown, new CellRange(new CellAddress(0, 0), new CellAddress(MostRows - 1, MostColumns - 1))));
    }
}
