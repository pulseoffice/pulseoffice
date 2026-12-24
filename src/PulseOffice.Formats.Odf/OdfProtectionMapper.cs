using System.Xml.Linq;
using PulseOffice.Sheets;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

public sealed class OdfProtectionMapper
{
    private const string Sha256 = "http://www.w3.org/2000/09/xmldsig#sha256";
    private const string Unreadable = "unreadable";
    private const string ExcelLegacy = "http://docs.oasis-open.org/office/ns/table/legacy-hash-excel";
    private static readonly XNamespace Ours = "urn:pulseoffice:spreadsheet";
    private readonly XName _editObjects = Ours + "edit-objects";
    private readonly XName _windowsProtected = Ours + "windows-protected";

    public IReadOnlyList<Func<SheetProtection, bool>> ExtensionPermissions =>
        [p => p.AllowEditObjects, .. OwnOptions.Select(option => option.Get)];

    private readonly ProtectionOption[] OwnOptions =
    [
        new("format-cells", p => p.AllowFormatCells, (p, v) => p with { AllowFormatCells = v }),
        new("format-columns", p => p.AllowFormatColumns, (p, v) => p with { AllowFormatColumns = v }),
        new("format-rows", p => p.AllowFormatRows, (p, v) => p with { AllowFormatRows = v }),
        new("insert-hyperlinks", p => p.AllowInsertHyperlinks, (p, v) => p with { AllowInsertHyperlinks = v }),
        new("sort", p => p.AllowSort, (p, v) => p with { AllowSort = v }),
        new("use-pivot-tables", p => p.AllowPivotTables, (p, v) => p with { AllowPivotTables = v }),
        new("edit-scenarios", p => p.AllowEditScenarios, (p, v) => p with { AllowEditScenarios = v }),
    ];

    public void Write(Worksheet sheet, XElement table)
    {
        WriteAllowedRanges(sheet, table);
        if (!sheet.Protection.IsEnabled) return;

        table.Add(new XAttribute(Namespaces.Table + "protected", "true"));
        Key(table, sheet.Protection.PasswordHash);
        if (sheet.Protection.AllowEditObjects) table.Add(new XAttribute(_editObjects, "true"));
        foreach (var option in OwnOptions)
            if (option.Get(sheet.Protection)) table.Add(new XAttribute(Ours + option.Token, "true"));

        var options = new XElement(Namespaces.Loext + "table-protection");
        foreach (var option in Options)
            if (option.Get(sheet.Protection)) options.Add(new XAttribute(Namespaces.Loext + option.Token, "true"));
        table.AddFirst(options);
    }

    private void WriteAllowedRanges(Worksheet sheet, XElement table)
    {
        if (sheet.Protection.AllowedRanges.Count == 0) return;
        table.AddFirst(new XElement(Ours + "allowed-edit-ranges",
            sheet.Protection.AllowedRanges.Select(range => new XElement(Ours + "allowed-edit-range",
                new XAttribute(Ours + "title", range.Title),
                new XAttribute(Ours + "ranges", string.Join(" ", range.Ranges.Select(cells => cells.ToString()))),
                range.PasswordHash is { Length: > 0 } key ? new XAttribute(Ours + "key", key) : null))));
    }

    private void ReadAllowedRanges(XElement table, Worksheet sheet)
    {
        if (table.Element(Ours + "allowed-edit-ranges") is not { } list) return;
        sheet.Protection = sheet.Protection with
        {
            AllowedRanges = [.. list.Elements(Ours + "allowed-edit-range")
                .Select(element => new AllowedEditRange(
                    (string?)element.Attribute(Ours + "title") ?? string.Empty,
                    [.. ((string?)element.Attribute(Ours + "ranges") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Select(text => Sheets.Addressing.CellRange.TryParseA1(text, out var cells) ? cells
                            : Sheets.Addressing.CellAddress.TryParseA1(text, out var cell) ? new Sheets.Addressing.CellRange(cell, cell) : (Sheets.Addressing.CellRange?)null)
                        .OfType<Sheets.Addressing.CellRange>()],
                    (string?)element.Attribute(Ours + "key")))
                .Where(range => range.Ranges.Count > 0)],
        };
    }

    private sealed record ProtectionOption(string Token, Func<SheetProtection, bool> Get, Func<SheetProtection, bool, SheetProtection> Set);

    private readonly ProtectionOption[] Options =
    [
        new("select-protected-cells", p => p.AllowSelectLockedCells, (p, v) => p with { AllowSelectLockedCells = v }),
        new("select-unprotected-cells", p => p.AllowSelectUnlockedCells, (p, v) => p with { AllowSelectUnlockedCells = v }),
        new("insert-columns", p => p.AllowInsertColumns, (p, v) => p with { AllowInsertColumns = v }),
        new("insert-rows", p => p.AllowInsertRows, (p, v) => p with { AllowInsertRows = v }),
        new("delete-columns", p => p.AllowDeleteColumns, (p, v) => p with { AllowDeleteColumns = v }),
        new("delete-rows", p => p.AllowDeleteRows, (p, v) => p with { AllowDeleteRows = v }),
        new("use-autofilter", p => p.AllowFilter, (p, v) => p with { AllowFilter = v }),
    ];

    public void Write(Workbook workbook, XElement spreadsheet)
    {
        if (!workbook.Protection.IsEnabled) return;

        if (workbook.Protection.Structure) spreadsheet.Add(new XAttribute(Namespaces.Table + "structure-protected", "true"));
        if (workbook.Protection.Windows) spreadsheet.Add(new XAttribute(_windowsProtected, "true"));
        Key(spreadsheet, workbook.Protection.PasswordHash);
    }

    public void Read(XElement table, Worksheet sheet)
    {
        ReadAllowedRanges(table, sheet);
        if ((string?)table.Attribute(Namespaces.Table + "protected") != "true") return;

        var protection = sheet.Protection with
        {
            IsEnabled = true,
            PasswordHash = HashOf(table),
            AllowEditObjects = (string?)table.Attribute(_editObjects) == "true",
        };
        foreach (var option in OwnOptions)
            protection = option.Set(protection, (string?)table.Attribute(Ours + option.Token) == "true");
        var options = table.Element(Namespaces.Loext + "table-protection")
            ?? table.Element(Namespaces.Table + "table-protection");
        if (options is not null)
            foreach (var option in Options)
                protection = option.Set(protection, options.Attributes().Any(attribute => attribute.Name.LocalName == option.Token && attribute.Value == "true"));
        sheet.Protection = protection;
    }

    public void Read(XElement spreadsheet, Workbook workbook)
    {
        var structure = (string?)spreadsheet.Attribute(Namespaces.Table + "structure-protected") == "true";
        var windows = (string?)spreadsheet.Attribute(_windowsProtected) == "true";
        if (!structure && !windows) return;

        workbook.Protection = workbook.Protection with { Structure = structure, Windows = windows, PasswordHash = HashOf(spreadsheet) };
    }

    public void Key(XElement element, string? hash)
    {
        hash = PasswordKey.ForOdf(hash);
        if (hash is not { Length: > 0 } || hash == Unreadable) return;
        if (hash.StartsWith(PasswordKey.OdfPrefix, StringComparison.Ordinal))
        {
            var parts = hash[PasswordKey.OdfPrefix.Length..].Split('|');
            if (parts.Length is < 2 or > 3) return;
            element.Add(new XAttribute(Namespaces.Table + "protection-key", parts[^1]));
            if (parts[0].Length > 0) element.Add(new XAttribute(Namespaces.Table + "protection-key-digest-algorithm", parts[0]));
            if (parts.Length == 3 && parts[1].Length > 0) element.Add(new XAttribute(Namespaces.Loext + "protection-key-digest-algorithm-2", parts[1]));
            return;
        }
        if (hash.StartsWith(PasswordKey.OoxmlLegacyPrefix, StringComparison.Ordinal))
        {
            if (!int.TryParse(hash[PasswordKey.OoxmlLegacyPrefix.Length..], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var legacy)
                || legacy is < 0 or > 0xFFFF) return;
            element.Add(
                new XAttribute(Namespaces.Table + "protection-key", Convert.ToBase64String([(byte)(legacy >> 8), (byte)legacy])),
                new XAttribute(Namespaces.Table + "protection-key-digest-algorithm", ExcelLegacy));
            return;
        }
        if (hash.StartsWith(PasswordKey.OoxmlPrefix, StringComparison.Ordinal)) return;

        element.Add(
            new XAttribute(Namespaces.Table + "protection-key", hash),
            new XAttribute(Namespaces.Table + "protection-key-digest-algorithm", Sha256));
    }

    public string? HashOf(XElement element)
    {
        if ((string?)element.Attribute(Namespaces.Table + "protection-key") is not { Length: > 0 } key) return null;

        var algorithm = (string?)element.Attribute(Namespaces.Table + "protection-key-digest-algorithm") ?? string.Empty;
        var second = (string?)element.Attribute(Namespaces.Loext + "protection-key-digest-algorithm-2") ?? string.Empty;
        if (algorithm == ExcelLegacy && second.Length == 0 && LegacyBytes(key) is { } bytes)
            return PasswordKey.OoxmlLegacyPrefix + ((bytes[0] << 8) | bytes[1]).ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
        return algorithm == Sha256 && second.Length == 0 ? key : $"{PasswordKey.OdfPrefix}{algorithm}|{second}|{key}";
    }

    private byte[]? LegacyBytes(string key)
    {
        var bytes = new byte[3];
        return Convert.TryFromBase64String(key, bytes, out var written) && written == 2 ? bytes[..2] : null;
    }
}
