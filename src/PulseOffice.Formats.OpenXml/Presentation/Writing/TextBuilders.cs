using DocumentFormat.OpenXml;
using PulseOffice.Formats.OpenXml.DrawingML;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed record LayoutPlaceholder(PlaceholderTemplate Template, PlaceholderSlot Slot, bool Grouped);

internal sealed class TextShapeBuilder(OoxmlWriteUnits units, ShapeTreeFactory trees, ParagraphBuilder paragraphs, BodyPropertiesBuilder bodies, PlaceholderRunInheritance inheritance)
{
    public void Follow(ITextTheme? theme) => _styles.Follow(theme);

    public P.Shape Build(uint id, TextElement element, Theme theme, IDrawingRunLinks links, LayoutPlaceholder? layout = null)
    {
        var body = new P.TextBody(bodies.Build(element.Text.Frame), new D.ListStyle());
        Func<TextParagraph, bool>? inherits = element.Text.Role switch
        {
            PlaceholderRole.Free => null,
            PlaceholderRole.Title => paragraph => !paragraph.IsListItem && paragraph.BulletLevel == 0,
            PlaceholderRole.Body => paragraph => paragraph is { Bullet: true, Numbered: false } && (paragraph.BulletLevel > 0 || layout is not null && layout.Template.Seed is { Bullet: true, MarginLeft: null, Indent: null }),
            _ => _ => false,
        };
        foreach (var paragraph in element.Text.Paragraphs) body.Append(paragraphs.Build(paragraph, theme, links, inherits));
        if (element.Text.Paragraphs.Count == 0) body.Append(new D.Paragraph());

        var slot = element.Text.Slot ?? layout?.Slot ?? new PlaceholderSlot(element.Text.Role switch
        {
            PlaceholderRole.Title => "title",
            PlaceholderRole.Subtitle => "subTitle",
            PlaceholderRole.Picture => "pic",
            _ => "body",
        });
        var matched = layout is not null && element.Text.Role != PlaceholderRole.Free
            && slot.Kind == layout.Slot.Kind && slot.Index == layout.Slot.Index;
        if (matched) inheritance.Trim(body, layout!.Template.Seed);
        var follows = matched && !layout!.Grouped && layout.Template.IsFollowedBy(element);
        var shape = element.Text.Role == PlaceholderRole.Free
            ? trees.TextBox(id, units.Transform(element.Bounds), body)
            : trees.Placeholder(id, element.Text.Role, slot, follows ? null : units.Transform(element.Bounds), body);
        if (element.Backdrop is { } backdrop && shape.ShapeProperties is { } properties)
        {
            properties.GetFirstChild<D.PresetGeometry>()?.Remove();
            properties.GetFirstChild<D.NoFill>()?.Remove();
            properties.Append(backdrop.Outline is { } outline ? _custom.CustomGeometry(outline.ToOutline()) : _geometry.Build(backdrop.AsShape(element.Id)));
            properties.Append(_styles.Fill(backdrop.Fill));
            properties.Append(_styles.Line(backdrop.Line));
            if (_styles.Effects(backdrop.Style) is { } effects) properties.Append(effects);
            if (_styles.Scene(backdrop.Style) is { } scene) properties.Append(scene);
            if (_styles.Bevel(backdrop.Style) is { } bevel) properties.Append(bevel);
        }
        if (shape.NonVisualShapeProperties?.NonVisualDrawingProperties is { } drawing)
        {
            if (element.Name is { Length: > 0 } name) drawing.Name = name;
            if (element.Title is { Length: > 0 } title) drawing.Title = title;
            if (element.Description is { Length: > 0 } description) drawing.Description = description;
        }
        return shape;
    }

    private readonly XlsxShapeStyleMapper _styles = new();

    private readonly DrawingPresetGeometry _geometry = new();

    private readonly OoxmlGeometry _custom = new();
}

internal sealed class SeedListStyleBuilder(OoxmlWriteUnits units)
{
    private const int MaximumIndentEmu = 51206400;

    private readonly PulseOffice.Text.Rich.Bidi.AlignMirroring _aligns = new();

    public D.ListStyle Build(TextParagraph seed)
    {
        if (seed is { Bullet: false, MarginLeft: null, Indent: null }) seed = seed with { MarginLeft = seed.EffectiveMarginLeft, Indent = seed.EffectiveIndent };
        var defaults = new D.DefaultRunProperties
        {
            FontSize = (int)Math.Clamp(double.IsFinite(seed.FontSize) ? Math.Round(seed.FontSize * 100) : 1800, 100, 400000),
            Bold = seed.Bold,
            Italic = seed.Italic,
        };
        if (seed.ColorRole is { } role) defaults.Append(new D.SolidFill(new D.SchemeColor { Val = units.Scheme(role) }));
        else if (seed.Color is { } argb) defaults.Append(new D.SolidFill(new D.RgbColorModelHex { Val = units.Hex(argb) }));
        defaults.Append(new D.LatinFont { Typeface = seed.MajorFont ? "+mj-lt" : "+mn-lt" });

        var level = new D.Level1ParagraphProperties(
            seed.Bullet ? new D.CharacterBullet { Char = "•" } : new D.NoBullet(),
            defaults)
        {
            Alignment = units.Align(_aligns.Physical(seed.Align, seed.Direction)),
        };
        var mirrored = seed.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft;
        if (seed.Direction is not null) level.RightToLeft = mirrored;
        if (seed.MarginLeft is { } margin && double.IsFinite(margin))
        {
            var start = (int)Math.Clamp(Math.Round(margin * 12700), 0, MaximumIndentEmu);
            if (mirrored) (level.LeftMargin, level.RightMargin) = (0, start);
            else level.LeftMargin = start;
        }
        if (seed.Indent is { } indent && double.IsFinite(indent)) level.Indent = (int)Math.Clamp(Math.Round(indent * 12700), -MaximumIndentEmu, MaximumIndentEmu);
        return new D.ListStyle(level);
    }
}

internal sealed class PlaceholderRunInheritance(SeedListStyleBuilder seeds)
{
    public void Trim(P.TextBody body, TextParagraph seed)
    {
        var level = seeds.Build(seed).Level1ParagraphProperties!;
        var defaults = level.GetFirstChild<D.DefaultRunProperties>()!;
        foreach (var paragraph in body.Elements<D.Paragraph>())
        {
            if (paragraph.ParagraphProperties is { } properties)
            {
                if ((properties.Level?.Value ?? 0) != 0) continue;
                if (properties.Alignment?.Value == level.Alignment?.Value) properties.Alignment = null;
            }
            foreach (var run in paragraph.Descendants<D.RunProperties>()) Trim(run, defaults);
            if (paragraph.GetFirstChild<D.EndParagraphRunProperties>() is { } end) Trim(end, defaults);
        }
    }

    private void Trim(OpenXmlCompositeElement run, D.DefaultRunProperties defaults)
    {
        foreach (var name in new[] { "sz", "b", "i" })
        {
            var own = run.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name && attribute.NamespaceUri.Length == 0);
            var inherited = defaults.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name && attribute.NamespaceUri.Length == 0);
            if (!string.IsNullOrEmpty(own.LocalName) && !string.IsNullOrEmpty(inherited.LocalName) && own.Value == inherited.Value) run.RemoveAttribute(name, string.Empty);
        }
        foreach (var child in run.ChildElements.ToList())
            if ((child is D.SolidFill || child is D.LatinFont) && defaults.ChildElements.Any(candidate => candidate.GetType() == child.GetType() && candidate.OuterXml == child.OuterXml))
                child.Remove();
    }
}
