using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxPivotNumberFormats
{
    public uint? FileFormatId(string code, PivotFormatTarget formats)
    {
        foreach (var (id, builtIn) in PulseOffice.Sheets.Formatting.NumberFormatCatalog.BuiltInFormats)
            if (string.Equals(builtIn, code, StringComparison.OrdinalIgnoreCase)) return (uint)id;
        if (formats.Styles is null) return null;
        var custom = formats.Catalog.Register(code);
        return formats.Styles.DeclareNumberFormat(custom, code);
    }

    public string? FormatCodeOf(uint? fileId, IReadOnlyDictionary<uint, string> codes)
    {
        if (fileId is not { } id || id == 0) return null;
        if (codes.TryGetValue(id, out var code)) return code;
        return PulseOffice.Sheets.Formatting.NumberFormatCatalog.BuiltInFormats.TryGetValue((int)id, out var builtIn) ? builtIn : null;
    }

    public Dictionary<uint, string> FormatCodes(WorkbookPart workbookPart)
    {
        var codes = new Dictionary<uint, string>();
        foreach (var format in workbookPart.WorkbookStylesPart?.Stylesheet?.NumberingFormats?.Elements<NumberingFormat>() ?? [])
            if (format.NumberFormatId?.Value is { } id && format.FormatCode?.Value is { Length: > 0 } code) codes.TryAdd(id, code);
        return codes;
    }
}
