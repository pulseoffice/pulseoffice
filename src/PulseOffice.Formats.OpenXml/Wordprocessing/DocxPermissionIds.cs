using System.Globalization;
using PulseOffice.Documents.Marks;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

internal static class DocxPermissionIds
{
    private const string Prefix = "perm";

    public static int Of(string rangeId)
    {
        var digits = new string([.. rangeId.Reverse().TakeWhile(char.IsAsciiDigit).Reverse()]);
        if (digits.Length is > 0 and < 10 && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return number;
        var hash = 17;
        foreach (var character in rangeId) hash = unchecked(hash * 31 + character);
        return hash & int.MaxValue;
    }

    public static string Name(int? id) => Prefix + (id ?? 0).ToString(CultureInfo.InvariantCulture);

    public static string Editor(W.PermStart start) =>
        start.EditorGroup?.InnerText is { Length: > 0 } group && group != EditableRangeMark.Everyone ? Groups.Contains(group) ? GroupPrefix + group : EditableRangeMark.Everyone
        : start.Ed?.Value is { Length: > 0 } editor ? editor : EditableRangeMark.Everyone;

    public static W.RangePermissionEditingGroupValues? Group(string editor) =>
        editor.StartsWith(GroupPrefix, StringComparison.Ordinal) && Groups.Contains(editor[GroupPrefix.Length..])
            ? new W.RangePermissionEditingGroupValues(editor[GroupPrefix.Length..])
            : null;

    private const string GroupPrefix = "group:";

    private static readonly HashSet<string> Groups = new(StringComparer.Ordinal) { "none", "administrators", "contributors", "editors", "owners", "current" };
}
