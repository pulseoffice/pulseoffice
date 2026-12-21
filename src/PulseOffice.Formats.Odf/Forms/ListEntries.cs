using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Forms;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class OdfListEntries
{
    private const string LegacyDropdown = "Dropdown";

    private readonly XName _item = Namespaces.Form + "item";
    private readonly XName _option = Namespaces.Form + "option";
    private readonly XName _label = Namespaces.Form + "label";
    private readonly XName _selected = Namespaces.Form + "selected";
    private readonly XName _currentlySelected = Namespaces.Form + "current-selected";
    private readonly XName _dropdown = Namespaces.Form + "dropdown";
    private readonly XName _size = Namespaces.Form + "size";
    private readonly XName _multiple = Namespaces.Form + "multiple";

    public IEnumerable<XElement> Build(FormControlObject control)
    {
        var name = control.ControlKind == FormControlKind.ComboBox ? _item : _option;
        var selected = control.ControlKind == FormControlKind.ListBox ? control.Properties.Value.SelectedIndices : [];

        return control.Properties.Items.Select((label, index) => new XElement(name,
            new XAttribute(_label, label),
            selected.Contains(index) ? new[] { new XAttribute(_selected, "true"), new XAttribute(_currentlySelected, "true") } : null,
            label));
    }

    public string? ChosenText(FormControlObject control) =>
        control.ControlKind == FormControlKind.ComboBox && control.Properties.Value.SelectedIndices is [var index, ..]
            ? control.Properties.Items.ElementAtOrDefault(index)
            : null;

    public IReadOnlyList<string> Read(XElement element) =>
        [.. Entries(element).Select(entry => entry.Attribute(_label)?.Value ?? entry.Value)];

    public void WriteAttributes(XElement element, FormControlObject control)
    {
        if (control.ControlKind is not (FormControlKind.ListBox or FormControlKind.ComboBox)) return;
        var properties = control.Properties;
        element.SetAttributeValue(_dropdown, properties.Dropdown ? "true" : "false");
        element.SetAttributeValue(_size, properties.DropdownLines.ToString(CultureInfo.InvariantCulture));
        if (control.ControlKind == FormControlKind.ListBox && properties.MultiSelect) element.SetAttributeValue(_multiple, "true");
    }

    public FormControlProperties ReadAttributes(XElement element, FormControlProperties properties, FormControlKind? kind, FormPropertyBag bag)
    {
        if (kind is not (FormControlKind.ListBox or FormControlKind.ComboBox)) return properties;

        var combo = kind == FormControlKind.ComboBox;
        var chosen = combo ? Chosen(properties) : Selection(element);
        return properties with
        {
            Dropdown = element.Attribute(_dropdown)?.Value is { } dropdown ? dropdown == "true" : combo && (bag.Flag(LegacyDropdown) ?? true),
            DropdownLines = int.TryParse(element.Attribute(_size)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size)
                ? Math.Clamp(size, 1, 1000)
                : properties.DropdownLines,
            MultiSelect = properties.MultiSelect || (!combo && element.Attribute(_multiple)?.Value == "true"),
            Value = properties.Value with { SelectedIndices = chosen },
        };
    }

    private IEnumerable<XElement> Entries(XElement element) =>
        element.Elements().Where(child => child.Name == _item || child.Name == _option);

    private IReadOnlyList<int> Selection(XElement element) =>
        [.. Entries(element).Select((entry, index) => (entry, index))
            .Where(pair => (pair.entry.Attribute(_currentlySelected) ?? pair.entry.Attribute(_selected))?.Value == "true")
            .Select(pair => pair.index)];

    private IReadOnlyList<int> Chosen(FormControlProperties properties) =>
        properties.Value.Text is { } text && properties.Items.ToList().IndexOf(text) is >= 0 and var index ? [index] : [];
}
