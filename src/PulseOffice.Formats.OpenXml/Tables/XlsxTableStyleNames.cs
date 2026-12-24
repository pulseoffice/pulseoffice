namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxTableStyleNames
{
    private readonly IReadOnlyList<(string Key, string Excel)> _names =
    [
        ("default", "TableStyleLight1"),
        ("academic", "TableStyleLight8"),
        ("boxListBlue", "TableStyleMedium2"),
        ("boxListGreen", "TableStyleMedium7"),
        ("boxListRed", "TableStyleMedium3"),
        ("boxListYellow", "TableStyleMedium5"),
        ("elegant", "TableStyleDark1"),
        ("financial", "TableStyleLight15"),
        ("simpleGridColumns", "TableStyleLight16"),
        ("simpleGridRows", "TableStyleLight9"),
        ("simpleListShaded", "TableStyleLight2"),
    ];

    public string? Excel(string? key) =>
        key is not { Length: > 0 } ? null : _names.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.Ordinal)).Excel ?? key;

    public string? Key(string? excel) =>
        excel is not { Length: > 0 } ? null : _names.FirstOrDefault(entry => string.Equals(entry.Excel, excel, StringComparison.OrdinalIgnoreCase)).Key ?? excel;
}
