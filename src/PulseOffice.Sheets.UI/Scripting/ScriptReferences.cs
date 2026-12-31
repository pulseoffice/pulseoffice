using PulseOffice.Scripting;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.Scripting;

public interface IScriptReferences
{
    CellAddress Address(string? reference);

    CellRange Range(string? reference);

    CellRange? Scope(string? reference);

    IReadOnlyList<CellRange> Areas(string? reference);
}

public sealed class ScriptReferences : IScriptReferences
{
    public CellAddress Address(string? reference) =>
        reference is { Length: > 0 } && CellAddress.TryParseA1(reference, out var address)
            ? address
            : throw new ScriptArgumentException(new ScriptMessage($"'{reference}' is not a cell reference.", ScriptRefusals.ReferenceKey, reference ?? string.Empty), nameof(reference));

    public CellRange Range(string? reference) =>
        reference is { Length: > 0 } && CellRange.TryParseA1(reference, out var range)
            ? range
            : throw new ScriptArgumentException(new ScriptMessage($"'{reference}' is not a cell range.", ScriptRefusals.RangeKey, reference ?? string.Empty), nameof(reference));

    public IReadOnlyList<CellRange> Areas(string? reference) =>
        reference?.Split([';', ','], StringSplitOptions.TrimEntries) is { Length: > 1 } parts ? [.. parts.Select(Range)] : [Range(reference)];

    public CellRange? Scope(string? reference) => reference is not { Length: > 0 } ? null : Range(reference);
}

public interface IScriptColors
{
    string Hex(string? hex);

    string? OptionalHex(string? hex);
}

public sealed class ScriptColors : IScriptColors
{
    public string Hex(string? hex) =>
        hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit)
            ? hex.ToUpperInvariant()
            : throw new ScriptArgumentException(new ScriptMessage($"'{hex}' is not a colour: write it as #RRGGBB.", ScriptRefusals.ColourKey, hex ?? string.Empty), nameof(hex));

    public string? OptionalHex(string? hex) => hex is not { Length: > 0 } ? null : Hex(hex);
}
