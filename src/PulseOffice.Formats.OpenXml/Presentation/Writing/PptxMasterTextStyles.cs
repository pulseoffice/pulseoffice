using DocumentFormat.OpenXml;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PptxMasterTextStyles(IOutlineLevelFormats levels)
{
    private const double DefaultTitleSize = 40;

    private const double DefaultBodySize = 24;

    private const double ChromeSize = 12;

    public P.TextStyles Build(SlideMaster master)
    {
        ArgumentNullException.ThrowIfNull(master);
        var content = master.Template(SlideLayout.TitleAndContent);
        var title = content.Placeholders.FirstOrDefault(placeholder => placeholder.Role == PlaceholderRole.Title)?.Seed;
        var body = content.Placeholders.FirstOrDefault(placeholder => placeholder.Role is PlaceholderRole.Body or PlaceholderRole.Text)?.Seed;

        var titleStyle = new P.TitleStyle(new D.Level1ParagraphProperties(
            new D.NoBullet(),
            Defaults(Size(title?.FontSize, DefaultTitleSize), "+mj-lt", title?.Bold ?? false))
        { Alignment = D.TextAlignmentTypeValues.Left });

        var bodyStyle = new P.BodyStyle();
        var bodySize = Size(body?.FontSize, DefaultBodySize);
        for (var level = 0; level < levels.LevelCount; level++)
            bodyStyle.Append(Level(level, new D.CharacterBullet { Char = levels.Glyph(level) }, bodySize * levels.SizeFactor(level), "+mn-lt"));

        var otherStyle = new P.OtherStyle(Level(0, null, 18, "+mn-lt"));
        return new P.TextStyles(titleStyle, bodyStyle, otherStyle);
    }

    public D.ListStyle Chrome(D.TextAlignmentTypeValues align) =>
        new(new D.Level1ParagraphProperties(Defaults(ChromeSize, "+mn-lt", false)) { Alignment = align });

    public bool Writes(int level, bool bulleted, double? marginPoints, double? indentPoints) =>
        level >= 0 && level < levels.LevelCount
        && Same(marginPoints, Margin(level, bulleted)) && Same(indentPoints, Indent(level, bulleted));

    private bool Same(double? points, long emu) => points is { } value && Math.Abs(PulseOffice.Foundation.Units.Emu.FromPoints(value).Value - emu) <= 1;

    private long Margin(int level, bool bulleted) =>
        bulleted ? PulseOffice.Foundation.Units.Emu.FromPoints(levels.MarginPoints(level) - levels.IndentPoints(level)).Value : 0;

    private long Indent(int level, bool bulleted) =>
        bulleted ? PulseOffice.Foundation.Units.Emu.FromPoints(levels.IndentPoints(level)).Value : 0;

    private OpenXmlCompositeElement Level(int level, D.CharacterBullet? bullet, double size, string font)
    {
        var margin = Margin(level, bullet is not null);
        var indent = Indent(level, bullet is not null);
        OpenXmlCompositeElement properties = level switch
        {
            0 => new D.Level1ParagraphProperties(),
            1 => new D.Level2ParagraphProperties(),
            2 => new D.Level3ParagraphProperties(),
            3 => new D.Level4ParagraphProperties(),
            4 => new D.Level5ParagraphProperties(),
            5 => new D.Level6ParagraphProperties(),
            6 => new D.Level7ParagraphProperties(),
            7 => new D.Level8ParagraphProperties(),
            _ => new D.Level9ParagraphProperties(),
        };
        properties.SetAttribute(new OpenXmlAttribute("marL", string.Empty, margin.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        properties.SetAttribute(new OpenXmlAttribute("indent", string.Empty, indent.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        properties.SetAttribute(new OpenXmlAttribute("algn", string.Empty, "l"));
        if (bullet is null) properties.Append(new D.NoBullet());
        else properties.Append(new D.BulletFont { Typeface = "Arial" }, bullet);
        properties.Append(Defaults(size, font, false));
        return properties;
    }

    private D.DefaultRunProperties Defaults(double size, string font, bool bold)
    {
        var defaults = new D.DefaultRunProperties
        {
            FontSize = (int)Math.Clamp(Math.Round(size * 100), 100, 400000),
            Kerning = 1200,
        };
        if (bold) defaults.Bold = true;
        defaults.Append(new D.SolidFill(new D.SchemeColor { Val = D.SchemeColorValues.Text1 }));
        defaults.Append(new D.LatinFont { Typeface = font });
        return defaults;
    }

    private double Size(double? seed, double fallback) => seed is { } size && double.IsFinite(size) && size > 0 ? size : fallback;
}
