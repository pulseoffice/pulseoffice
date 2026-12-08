using Avalonia.Media;
using Avalonia.Media.Fonts;
using PulseOffice.Typography.OpenType;

namespace PulseOffice.Documents.UI.Fonts;

public interface IFontTableFile
{
    byte[] Assemble(IFontMemory font);
}

public sealed class FontTableFile(ISfntWriter writer) : IFontTableFile
{
    private static readonly string[] KnownTables =
    [
        "head", "hhea", "hmtx", "maxp", "OS/2", "name", "cmap", "post", "kern", "GPOS", "GSUB", "GDEF",
        "glyf", "loca", "cvt ", "fpgm", "prep", "gasp", "CFF ", "CFF2", "VORG", "vhea", "vmtx",
        "fvar", "gvar", "avar", "HVAR", "MVAR", "STAT", "BASE", "JSTF", "MATH", "hdmx", "LTSH", "VDMX", "PCLT",
    ];

    public byte[] Assemble(IFontMemory font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var tables = new List<SfntTable>();
        foreach (var tag in KnownTables)
        {
            if (!font.TryGetTable(OpenTypeTag.Parse(tag), out var table) || table.IsEmpty) continue;
            var copy = table.ToArray();
            tables.Add(new SfntTable(tag, copy, writer.CheckSum(copy)));
        }
        if (!tables.Any(table => table.Tag == "head") || !tables.Any(table => table.Tag == "hhea")) return [];
        var compact = tables.Any(table => table.Tag is "CFF " or "CFF2");
        return writer.Write(compact ? SfntWriter.CompactVersion : SfntWriter.TrueTypeVersion, tables);
    }
}
