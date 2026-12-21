using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Formats.OpenXml;

internal sealed record XlsxPivotLevelNote(int Field, IReadOnlyList<int> Outer, IReadOnlyCollection<string> Hidden, IReadOnlyCollection<string> Collapsed);

internal sealed class XlsxPivotLevelNotes
{
    private const string Uri = "{7C1F4B0E-52C3-4C0B-9B0C-3D6A1E8F2A71}";
    private const string Namespace = "urn:pulseoffice:pivot";
    private const string Prefix = "pulsepivot";

    public PivotTableDefinitionExtensionList? Write(PivotDefinition pivot, XlsxPivotGroups groups)
    {
        var root = new OpenXmlUnknownElement(Prefix, "calendar-levels", Namespace);
        root.AddNamespaceDeclaration(Prefix, Namespace);
        foreach (var field in pivot.Fields.Where(field => field.DateGrouping != DateGrouping.None && !field.DatePartOnly))
        {
            var levels = groups.Expand(field);
            if (levels.Count < 2) continue;
            var level = new OpenXmlUnknownElement(Prefix, "level", Namespace);
            level.SetAttribute(new OpenXmlAttribute("field", string.Empty, levels[^1].ToString(CultureInfo.InvariantCulture)));
            level.SetAttribute(new OpenXmlAttribute("outer", string.Empty, string.Join(' ', levels.SkipLast(1))));
            foreach (var key in field.ExcludedValues) level.AppendChild(Item("hidden", key));
            foreach (var key in field.CollapsedItems) level.AppendChild(Item("collapsed", key));
            root.AppendChild(level);
        }
        return root.HasChildren ? new PivotTableDefinitionExtensionList(new PivotTableDefinitionExtension(root) { Uri = Uri }) : null;
    }

    public IReadOnlyList<XlsxPivotLevelNote> Read(PivotTableDefinition definition)
    {
        var levels = definition.GetFirstChild<PivotTableDefinitionExtensionList>()?.Descendants()
            .Where(element => element.LocalName == "level" && element.NamespaceUri == Namespace) ?? [];
        return [.. levels.Select(NoteOf).OfType<XlsxPivotLevelNote>()];
    }

    private XlsxPivotLevelNote? NoteOf(OpenXmlElement level)
    {
        if (!int.TryParse(ValueOf(level, "field"), NumberStyles.None, CultureInfo.InvariantCulture, out var field)) return null;
        var outer = new List<int>();
        foreach (var part in (ValueOf(level, "outer") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var index)) return null;
            outer.Add(index);
        }
        return new XlsxPivotLevelNote(field, outer, Keys(level, "hidden"), Keys(level, "collapsed"));
    }

    private HashSet<string> Keys(OpenXmlElement level, string name) =>
        [.. level.ChildElements.Where(child => child.LocalName == name).Select(child => ValueOf(child, "key") ?? string.Empty)];

    private string? ValueOf(OpenXmlElement element, string name) =>
        element.GetAttributes().Where(attribute => attribute.LocalName == name).Select(attribute => attribute.Value).FirstOrDefault();

    private OpenXmlUnknownElement Item(string name, string key)
    {
        var item = new OpenXmlUnknownElement(Prefix, name, Namespace);
        item.SetAttribute(new OpenXmlAttribute("key", string.Empty, key));
        return item;
    }
}
