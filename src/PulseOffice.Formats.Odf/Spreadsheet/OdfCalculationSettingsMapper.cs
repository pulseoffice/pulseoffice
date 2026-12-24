using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Sheets;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

public sealed class OdfCalculationSettingsMapper
{
    public CalculationSettings Read(XElement spreadsheet)
    {
        var settings = spreadsheet.Element(Namespaces.Table + "calculation-settings");
        var iteration = settings?.Element(Namespaces.Table + "iteration");
        return new CalculationSettings
        {
            CaseSensitive = Flag(settings, "case-sensitive", true),
            AutomaticFindLabels = Flag(settings, "automatic-find-labels", true),
            WholeCellCriteria = Flag(settings, "search-criteria-must-apply-to-whole-cell", true),
            Criteria = Flag(settings, "use-wildcards", false) ? CriteriaSyntax.Wildcards
                : Flag(settings, "use-regular-expressions", true) ? CriteriaSyntax.RegularExpressions
                : CriteriaSyntax.Literal,
            Iterative = iteration?.Attribute(Namespaces.Table + "status")?.Value == "enable",
            MaxIterations = int.TryParse(iteration?.Attribute(Namespaces.Table + "steps")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var steps) && steps > 0
                ? steps : CalculationSettings.DefaultMaxIterations,
            MaxChange = double.TryParse(iteration?.Attribute(Namespaces.Table + "minimum-difference")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var change) && change >= 0
                ? change : CalculationSettings.DefaultMaxChange,
            DateEpoch = NullDate(settings),
            PrecisionAsShown = Flag(settings, "precision-as-shown", false),
        };
    }

    public CalculationSettings WithConfiguration(CalculationSettings calculation, XDocument? settings)
    {
        ArgumentNullException.ThrowIfNull(calculation);
        string? Item(string name) => settings?.Descendants(Config + "config-item-set")
            .FirstOrDefault(set => (string?)set.Attribute(Config + "name") == ConfigurationSet)?
            .Elements(Config + "config-item").FirstOrDefault(item => (string?)item.Attribute(Config + "name") == name)?.Value.Trim();
        return calculation with
        {
            ManualCalculation = Item(AutoCalculate) == "false",
            CalculatesBeforeSave = Item(CalculateBeforeSave) != "false",
        };
    }

    public IReadOnlyList<XElement> Configuration(CalculationSettings calculation)
    {
        ArgumentNullException.ThrowIfNull(calculation);
        if (!calculation.ManualCalculation && calculation.CalculatesBeforeSave) return [];
        XElement Item(string name, bool value) => new(Config + "config-item",
            new XAttribute(Config + "name", name), new XAttribute(Config + "type", "boolean"), Text(value));
        return [new XElement(Config + "config-item-set", new XAttribute(Config + "name", ConfigurationSet),
            Item(AutoCalculate, !calculation.ManualCalculation), Item(CalculateBeforeSave, calculation.CalculatesBeforeSave))];
    }

    private const string ConfigurationSet = "ooo:configuration-settings";
    private const string AutoCalculate = "AutoCalculate";
    private const string CalculateBeforeSave = "PulseOfficeCalculateBeforeSave";
    private static readonly XNamespace Config = "urn:oasis:names:tc:opendocument:xmlns:config:1.0";

    public DateOnly NullDate(XElement? settings) =>
        settings?.Element(Namespaces.Table + "null-date")?.Attribute(Namespaces.Table + "date-value")?.Value is { Length: >= 10 } text
        && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var epoch)
            ? epoch
            : CalculationSettings.StandardDateEpoch;

    public XElement Build(CalculationSettings settings)
    {
        var element = new XElement(Namespaces.Table + "calculation-settings",
            new XAttribute(Namespaces.Table + "case-sensitive", Text(settings.CaseSensitive)),
            new XAttribute(Namespaces.Table + "search-criteria-must-apply-to-whole-cell", Text(settings.WholeCellCriteria)),
            new XAttribute(Namespaces.Table + "automatic-find-labels", Text(settings.AutomaticFindLabels)),
            new XAttribute(Namespaces.Table + "use-regular-expressions", Text(settings.Criteria == CriteriaSyntax.RegularExpressions)),
            new XAttribute(Namespaces.Table + "use-wildcards", Text(settings.Criteria == CriteriaSyntax.Wildcards)));
        if (settings.PrecisionAsShown) element.Add(new XAttribute(Namespaces.Table + "precision-as-shown", "true"));
        if (!settings.UsesStandardDateEpoch)
            element.Add(new XElement(Namespaces.Table + "null-date",
                new XAttribute(Namespaces.Table + "date-value", settings.DateEpoch.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))));
        if (settings.Iterative || settings.MaxIterations != CalculationSettings.DefaultMaxIterations || settings.MaxChange != CalculationSettings.DefaultMaxChange)
            element.Add(new XElement(Namespaces.Table + "iteration",
                new XAttribute(Namespaces.Table + "status", settings.Iterative ? "enable" : "disable"),
                new XAttribute(Namespaces.Table + "steps", settings.MaxIterations.ToString(CultureInfo.InvariantCulture)),
                new XAttribute(Namespaces.Table + "minimum-difference", settings.MaxChange.ToString("R", CultureInfo.InvariantCulture))));
        return element;
    }

    private bool Flag(XElement? settings, string name, bool fallback) =>
        settings?.Attribute(Namespaces.Table + name)?.Value is { } value ? value == "true" : fallback;

    private string Text(bool value) => value ? "true" : "false";
}
