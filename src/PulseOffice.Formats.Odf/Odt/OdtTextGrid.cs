using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtTextGrid(OdtMeasure measure) : OdtXml
{
    private readonly TokenMap<TextGridMode> _modes = new(TextGridMode.None, "none",
        (TextGridMode.None, "none"), (TextGridMode.Lines, "line"), (TextGridMode.LinesAndCharacters, "both"));

    public void Write(XElement properties, PageStyle page)
    {
        if (page.FootnoteMaximumHeight.Value > 0) properties.Add(new XAttribute(Style + "footnote-max-height", measure.Length(page.FootnoteMaximumHeight)));
        if (page.TextGrid is not { } grid) return;
        properties.Add(
            new XAttribute(Style + "layout-grid-mode", _modes.Token(grid.Mode)),
            new XAttribute(Style + "layout-grid-lines", grid.LinesPerPage.ToString(CultureInfo.InvariantCulture)),
            new XAttribute(Style + "layout-grid-base-height", measure.Points(grid.BaseHeight)),
            new XAttribute(Style + "layout-grid-ruby-height", measure.Points(grid.RubyHeight)),
            new XAttribute(Style + "layout-grid-base-width", measure.Points(grid.CharacterWidth)),
            new XAttribute(Style + "layout-grid-color", measure.Hex(grid.Color)),
            new XAttribute(Style + "layout-grid-ruby-below", "false"),
            new XAttribute(Style + "layout-grid-print", grid.Print ? "true" : "false"),
            new XAttribute(Style + "layout-grid-display", grid.Display ? "true" : "false"),
            new XAttribute(Style + "layout-grid-snap-to", grid.SnapToCharacters ? "true" : "false"));
    }

    public void Read(XElement properties, PageStyle page)
    {
        page.FootnoteMaximumHeight = measure.Twips((string?)properties.Attribute(Style + "footnote-max-height")) is { Value: > 0 } maximum ? maximum : PulseOffice.Foundation.Units.Twip.Zero;
        if ((string?)properties.Attribute(Style + "layout-grid-mode") is not { } mode || _modes.Value(mode) == TextGridMode.None) return;
        var defaults = new PageTextGrid();
        page.TextGrid = new PageTextGrid
        {
            Mode = _modes.Value(mode),
            LinesPerPage = measure.Integer((string?)properties.Attribute(Style + "layout-grid-lines")) is > 0 and < 1000 and var lines ? lines : defaults.LinesPerPage,
            BaseHeight = Positive(properties, "layout-grid-base-height") ?? defaults.BaseHeight,
            RubyHeight = Positive(properties, "layout-grid-ruby-height") ?? 0,
            CharacterWidth = Positive(properties, "layout-grid-base-width") ?? defaults.CharacterWidth,
            Color = measure.Color((string?)properties.Attribute(Style + "layout-grid-color")) ?? defaults.Color,
            Print = (string?)properties.Attribute(Style + "layout-grid-print") == "true",
            Display = (string?)properties.Attribute(Style + "layout-grid-display") != "false",
            SnapToCharacters = (string?)properties.Attribute(Style + "layout-grid-snap-to") != "false",
        };
    }

    private double? Positive(XElement properties, string name) =>
        measure.Points((string?)properties.Attribute(Style + name)) is { } value && double.IsFinite(value) && value >= 0 && value < 1000 ? value : null;
}
