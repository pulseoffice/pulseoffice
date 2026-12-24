using System.Globalization;
using DocumentFormat.OpenXml;
using PulseOffice.Charts;
using C = DocumentFormat.OpenXml.Drawing.Charts;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlLabelRanges
{
    private const string ChartNamespace = "http://schemas.openxmlformats.org/drawingml/2006/chart";
    private const string Chart2012 = "http://schemas.microsoft.com/office/drawing/2012/chart";
    private const string SeriesUri = "{02D57815-91ED-43cb-92C2-25804820EDAC}";
    private const string LabelsUri = "{CE6537A1-D6FC-4f65-9D91-7224C49458BB}";
    private const int MostPoints = 100_000;

    private readonly OoxmlRangeFormulas _formulas = new();

    public void Write(OpenXmlCompositeElement series, ChartLabelCells? cells)
    {
        if (cells is null) return;
        var range = new OpenXmlUnknownElement("c15", "datalabelsRange", Chart2012);
        if (_formulas.Formula(cells.Reference) is { } formula) range.AppendChild(new DocumentFormat.OpenXml.Office2013.Drawing.Chart.Formula(formula));
        var cache = new OpenXmlUnknownElement("c15", "dlblRangeCache", Chart2012);
        cache.AppendChild(new C.PointCount { Val = (uint)cells.Texts.Count });
        for (var index = 0; index < cells.Texts.Count; index++)
            cache.AppendChild(new C.StringPoint { Index = (uint)index, NumericValue = new C.NumericValue(cells.Texts[index]) });
        range.AppendChild(cache);
        Append(series, Extension(SeriesUri, range));
    }

    public OpenXmlElement Shown()
    {
        var shown = new OpenXmlUnknownElement("c15", "showDataLabelsRange", Chart2012);
        shown.SetAttribute(new OpenXmlAttribute("val", string.Empty, "1"));
        return Wrapped(Extension(LabelsUri, shown));
    }

    private OpenXmlElement Extension(string uri, OpenXmlElement content)
    {
        var extension = new OpenXmlUnknownElement("c", "ext", ChartNamespace);
        extension.SetAttribute(new OpenXmlAttribute("uri", string.Empty, uri));
        extension.AddNamespaceDeclaration("c15", Chart2012);
        extension.AppendChild(content);
        return extension;
    }

    public bool Shows(OpenXmlElement? labels) =>
        labels is not null && labels.Descendants().Any(element => IsCellField(element) || element.LocalName == "showDataLabelsRange" && element.NamespaceUri == Chart2012
            && element.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "val").Value is "1" or "true");

    private bool IsCellField(OpenXmlElement element) =>
        element is DocumentFormat.OpenXml.Drawing.Field field && field.Type?.Value == "CELLRANGE";

    public ChartLabelCells? Read(OpenXmlCompositeElement series)
    {
        var range = series.ChildElements.Where(child => child.LocalName == "extLst").SelectMany(list => list.Descendants())
            .FirstOrDefault(element => element.LocalName == "datalabelsRange" && element.NamespaceUri == Chart2012);
        if (range is null) return null;
        var formula = range.ChildElements.FirstOrDefault(child => child.LocalName == "f")?.InnerText;
        var cache = range.ChildElements.FirstOrDefault(child => child.LocalName == "dlblRangeCache");
        var count = int.TryParse(cache?.ChildElements.FirstOrDefault(child => child.LocalName == "ptCount")?.GetAttributes()
            .FirstOrDefault(attribute => attribute.LocalName == "val").Value, NumberStyles.None, CultureInfo.InvariantCulture, out var declared) ? Math.Min(declared, MostPoints) : 0;
        var texts = Enumerable.Repeat(string.Empty, count).ToArray();
        foreach (var point in cache?.ChildElements.Where(child => child.LocalName == "pt") ?? [])
            if (int.TryParse(point.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == "idx").Value, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                && index >= 0 && index < count)
                texts[index] = point.ChildElements.FirstOrDefault(child => child.LocalName == "v")?.InnerText ?? string.Empty;
        return new ChartLabelCells(_formulas.Model(formula), texts);
    }

    private void Append(OpenXmlCompositeElement owner, OpenXmlElement extension)
    {
        if (owner.ChildElements.FirstOrDefault(child => child.LocalName == "extLst") is OpenXmlCompositeElement list) list.AppendChild(extension);
        else owner.AppendChild(Wrapped(extension));
    }

    private OpenXmlElement Wrapped(OpenXmlElement extension)
    {
        var list = new OpenXmlUnknownElement("c", "extLst", ChartNamespace);
        list.AppendChild(extension);
        return list;
    }
}
