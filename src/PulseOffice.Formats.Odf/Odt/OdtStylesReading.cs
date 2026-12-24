using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using OdfListPictures = PulseOffice.Formats.Odf.TextCodecs.OdfListPictures;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtFontFaceIndex : OdtXml
{
    public Dictionary<string, string> Read(params XElement?[] declarations)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var face in declarations.OfType<XElement>().SelectMany(d => d.Elements(Style + "font-face")))
        {
            var name = (string?)face.Attribute(Style + "name");
            if (name is null) continue;
            var family = ((string?)face.Attribute(Svg + "font-family") ?? name).Trim().Trim('\'', '"');
            map.TryAdd(name, family);
        }
        return map;
    }
}

internal sealed class OdtStylesReader(
    OdtTextGrid grids,
    OdtCharacterCodec characters,
    OdtParagraphCodec paragraphs,
    OdtFrameCodec frames,
    OdtColumnsCodec columns,
    OdtMeasure measure,
    OdtStyleNames names,
    OdtNumberFormats numbers,
    OdtVocabulary vocabulary,
    OdtBorders borders,
    OdtWatermarks watermarks,
    OdtChangeReader changes,
    OdfListPictures pictures) : OdtXml
{
    private readonly OdtTableRegionNames _regionNames = new();

    private readonly OdtTableTemplates _templates = new(measure, borders, characters);

    public void RegisterNames(XElement? styles, XElement? masters, XElement? contentAutomatic, XElement? stylesAutomatic, OdtReadContext context)
    {
        foreach (var style in (styles?.Elements() ?? []).Concat(contentAutomatic?.Elements(Text + "list-style") ?? []).Concat(stylesAutomatic?.Elements(Text + "list-style") ?? []))
        {
            if ((string?)style.Attribute(Style + "name") is not { } encoded) continue;
            context.StyleNames.Add(encoded, (string?)style.Attribute(Style + "display-name") ?? names.Decode(encoded));
        }
        foreach (var master in masters?.Elements(Style + "master-page") ?? [])
        {
            if ((string?)master.Attribute(Style + "name") is not { } encoded) continue;
            context.PageNames.Add(encoded, (string?)master.Attribute(Style + "display-name") ?? names.Decode(encoded));
        }
    }

    public void Read(XElement? styles, XElement? contentAutomatic, XElement? stylesAutomatic, OdtReadContext context)
    {
        var sheet = context.Document.Styles;
        var relative = new Dictionary<string, double>(StringComparer.Ordinal);

        if (styles?.Elements(Style + "default-style").FirstOrDefault(d => (string?)d.Attribute(Style + "family") == "paragraph") is { } defaults)
        {
            var text = defaults.Element(Style + "text-properties");
            sheet.DefaultParagraph = paragraphs.Read(defaults.Element(Style + "paragraph-properties"), text, context.Drawings).Over(sheet.DefaultParagraph);
            sheet.DefaultCharacter = characters.Read(text, context.FontFaces).Properties.Over(sheet.DefaultCharacter);
            if (measure.Points((string?)defaults.Element(Style + "paragraph-properties")?.Attribute(Style + "tab-stop-distance")) is { } distance && double.IsFinite(distance) && distance >= 0)
                sheet.DefaultTabInterval = distance;
        }

        var templateParagraphs = (styles?.Elements(Table + "table-template") ?? []).SelectMany(_templates.OwnParagraphStyles).ToHashSet(StringComparer.Ordinal);
        foreach (var style in styles?.Elements(Style + "style") ?? [])
        {
            var family = (string?)style.Attribute(Style + "family");
            var name = Name(style, context);
            if (name is null) continue;
            if (family == "paragraph" && templateParagraphs.Contains((string?)style.Attribute(Style + "name") ?? string.Empty)) continue;

            switch (family)
            {
                case "paragraph" when !sheet.Paragraph.Contains(name):
                    sheet.Paragraph.Add(ParagraphStyle(style, name, context, relative));
                    break;
                case "text" when !sheet.Character.Contains(name):
                    var reading = characters.Read(style.Element(Style + "text-properties"), context.FontFaces);
                    var character = Common(new CharacterStyle(name) { Character = reading.Properties, LinkedStyleName = Linked(style, context) }, style, context);
                    if (reading.RelativeSize is { } factor) relative["c:" + name] = factor;
                    sheet.Character.Add(character);
                    break;
                case "graphic" when !sheet.Frame.Contains(name):
                    sheet.Frame.Add(Common(new FrameStyle(name) { Frame = frames.Read(style.Element(Style + "graphic-properties")) }, style, context));
                    break;
                case "table" when !sheet.Table.Contains(name):
                    sheet.Table.Add(TableStyle(style, name, context));
                    break;
            }
        }

        foreach (var template in styles?.Elements(Table + "table-template") ?? [])
        {
            if ((string?)template.Attribute(Table + "name") is not { Length: > 0 } encoded) continue;
            var name = context.StyleNames.Resolve(encoded);
            if (sheet.Table.Contains(name)) continue;
            XElement? Named(string named, string family) => styles!.Elements(Style + "style")
                .FirstOrDefault(style => (string?)style.Attribute(Style + "name") == named && (string?)style.Attribute(Style + "family") == family);
            sheet.Table.Add(new PulseOffice.Documents.Styles.TableStyle(name) { Table = _templates.Read(template, Named, context.FontFaces) });
        }

        foreach (var list in (styles?.Elements(Text + "list-style") ?? []).Concat(contentAutomatic?.Elements(Text + "list-style") ?? []).Concat(stylesAutomatic?.Elements(Text + "list-style") ?? []))
            if (Name(list, context) is { } name && !sheet.List.Contains(name))
                sheet.List.Add(ListStyle(list, name, context));

        if (styles?.Element(Text + "outline-style") is { } outline)
        {
            var levels = sheet.Outline.Levels.ToArray();
            foreach (var level in outline.Elements(Text + "outline-level-style"))
                if (measure.Integer((string?)level.Attribute(Text + "level")) is { } number && number >= 1 && number <= levels.Length)
                    levels[number - 1] = Level(level, context) with { Format = numbers.Value((string?)level.Attribute(Style + "num-format") ?? string.Empty, (string?)level.Attribute(Pt + "num-format")) };
            sheet.Outline = new ListStyle(sheet.Outline.Name, levels);
        }

        if (styles?.Element(Text + "linenumbering-configuration") is { } numbering && (string?)numbering.Attribute(Text + "number-lines") != "false")
            context.Document.LineNumbering = new LineNumbering(Math.Max(1, measure.Integer((string?)numbering.Attribute(Text + "increment")) ?? 5))
            {
                Side = (string?)numbering.Attribute(Text + "number-position") is "right" or "outer" ? LineNumberSide.Right : LineNumberSide.Left,
                Distance = measure.Points((string?)numbering.Attribute(Text + "offset")) ?? 0.5 * 72 / 2.54,
                RestartEachPage = (string?)numbering.Attribute(Text + "restart-on-page") == "true",
                CountBlankLines = (string?)numbering.Attribute(Text + "count-empty-lines") != "false",
                RestartEachSection = (string?)numbering.Attribute(Pt + "restart-on-section") == "true",
                Start = Math.Clamp(measure.Integer((string?)numbering.Attribute(Pt + "start")) ?? 1, 1, 32_767),
            };

        foreach (var configuration in styles?.Elements(Text + "notes-configuration") ?? [])
        {
            var settings = Notes(configuration, context);
            if (vocabulary.NoteClass.Value((string?)configuration.Attribute(Text + "note-class")) == NoteKind.Endnote)
                context.Document.Notes.EndnoteSettings = settings with
                {
                    Placement = (string?)configuration.Attribute(Pt + "endnotes-position") == "section" ? NotePlacement.SectionEnd : context.Document.Notes.EndnoteSettings.Placement,
                };
            else context.Document.Notes.FootnoteSettings = settings with { Placement = FootnotePlacement((string?)configuration.Attribute(Text + "footnotes-position")) };
        }

        sheet.BreakInheritanceCycles();
        sheet.DropDanglingLinks([.. sheet.Paragraph.All, .. sheet.Character.All]);
        Resolve(sheet, relative);
    }

    public void ReadPages(XElement? automatic, XElement? masters, OdtReadContext context, OdtBlockReader blocks)
    {
        var layouts = automatic?.Elements(Style + "page-layout")
            .Where(layout => layout.Attribute(Style + "name") is not null)
            .GroupBy(layout => (string)layout.Attribute(Style + "name")!)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal) ?? [];
        if (layouts.Values.Select(layout => layout.Element(Style + "page-layout-properties")?.Element(Style + "footnote-sep")).FirstOrDefault(separator => separator is not null) is { } rule)
            context.Document.Notes.FootnoteSeparator = Separator(rule);

        foreach (var master in masters?.Elements(Style + "master-page") ?? [])
        {
            if ((string?)master.Attribute(Style + "name") is not { } encoded) continue;
            var name = context.PageNames.Resolve(encoded);
            if (context.Document.Styles.Page.Contains(name)) continue;

            var page = new PageStyle(name)
            {
                NextStyleName = (string?)master.Attribute(Style + "next-style-name") is { Length: > 0 } next ? context.PageNames.Resolve(next) : null,
                DisplayName = (string?)master.Attribute(Pt + "display-name"),
                ParentName = (string?)master.Attribute(Pt + "parent-name"),
                Hidden = (string?)master.Attribute(Pt + "hidden") == "true",
            };
            if ((string?)master.Attribute(Style + "page-layout-name") is { } layoutName && layouts.TryGetValue(layoutName, out var layout))
            {
                Layout(page, layout);
                if (layout.Element(Style + "page-layout-properties")?.Element(Style + "footnote-sep") is { } own
                    && Separator(own) is var separator && separator != context.Document.Notes.FootnoteSeparator)
                    page.FootnoteSeparator = separator;
            }

            Region(master, "header", page.Header, page, context, blocks);
            Region(master, "footer", page.Footer, page, context, blocks);
            if ((string?)master.Attribute(Pt + "first-page-different") is { } firstFlag) page.FirstPageDifferent = firstFlag == "true";
            if ((string?)master.Attribute(Pt + "even-pages-different") is { } evenFlag) page.EvenPagesDifferent = evenFlag == "true";
            context.Document.Styles.Page.Add(page);
        }

        context.Document.Styles.Page.BreakInheritanceCycles();
        if (context.Document.Styles.Page.All.Count > 0) return;
        context.Document.Styles.Page.Add(new PageStyle(PulseOffice.Documents.Styles.DefaultStyleNames.Standard));
        context.Document.InitialPageStyle = PulseOffice.Documents.Styles.DefaultStyleNames.Standard;
    }

    private void Region(XElement master, string kind, HeaderFooterContent region, PageStyle page, OdtReadContext context, OdtBlockReader blocks)
    {
        var main = master.Element(Style + kind);
        var left = master.Element(Style + (kind + "-left"));
        var first = master.Element(Style + (kind + "-first")) ?? master.Element(Loext + (kind + "-first"));
        foreach (var tracked in new[] { main, left, first }.OfType<XElement>().Select(part => part.Element(Text + "tracked-changes")).OfType<XElement>())
            changes.Regions(tracked, context, blocks);
        if (kind == "header")
        {
            page.Watermark = watermarks.Extract(main, context.Automatic) ?? page.Watermark;
            foreach (var variant in new[] { left, first }) watermarks.Extract(variant, context.Automatic);
            if ((string?)main?.Attribute(Pt + "watermark-only") == "true") return;
            if (page.Watermark is not null && main is not null && !main.Elements().Any(child => child.Name != Text + "sequence-decls")) return;
        }

        if (main is not null)
        {
            region.Enabled = (string?)main.Attribute(Style + "display") != "false";
            region.Default.Replace(Story(main, context, blocks));
        }
        if (left is not null)
        {
            if (Displayed(left)) page.EvenPagesDifferent = true;
            var even = new BlockContainer(Story(left, context, blocks));
            region.Even = (string?)left.Attribute(Pt + "same-as-default") == "true" || !Displayed(left) && Blank(left) ? null : even;
        }
        if (first is not null)
        {
            if (Displayed(first)) page.FirstPageDifferent = true;
            var firstContent = new BlockContainer(Story(first, context, blocks));
            region.First = (string?)first.Attribute(Pt + "same-as-default") == "true" || !Displayed(first) && Blank(first) ? null : firstContent;
        }
    }

    private List<Block> Story(XElement part, OdtReadContext context, OdtBlockReader blocks)
    {
        using var story = context.Lists.Story();
        return blocks.Read(part, context);
    }

    private bool Blank(XElement variant) =>
        variant.Elements().All(child => child.Name == Text + "p" && !child.Nodes().Any());

    private bool Displayed(XElement variant) => (string?)variant.Attribute(Style + "display") != "false";

    private void Layout(PageStyle page, XElement layout)
    {
        var properties = layout.Element(Style + "page-layout-properties");
        if (properties is not null)
        {
            var width = measure.Twips((string?)properties.Attribute(Fo + "page-width")) ?? page.Width;
            var height = measure.Twips((string?)properties.Attribute(Fo + "page-height")) ?? page.Height;
            var landscape = (string?)properties.Attribute(Style + "print-orientation") is { } orientation
                ? orientation == "landscape"
                : width.Value > height.Value;
            page.Orientation = landscape ? PageOrientation.Landscape : PageOrientation.Portrait;
            page.Size = landscape ? new DocumentSize(height, width) : new DocumentSize(width, height);
            var gutter = measure.Twips((string?)properties.Attribute(Pt + "gutter")) is { Value: > 0 } bound ? bound : Twip.Zero;
            var atTop = (string?)properties.Attribute(Pt + "gutter-at-top") == "true";
            var left = Margin(properties, "margin-left");
            var top = Margin(properties, "margin-top");
            page.Gutter = gutter;
            page.GutterAtTop = atTop;
            page.Margins = new Margins(
                atTop ? left : new Twip(Math.Max(0, left.Value - gutter.Value)), atTop ? new Twip(Math.Max(0, top.Value - gutter.Value)) : top,
                Margin(properties, "margin-right"), Margin(properties, "margin-bottom"));
            if (properties.Attribute(Style + "num-format") is { } format) page.NumberFormat = numbers.Value(format.Value);
            page.Background = measure.Fill((string?)properties.Attribute(Fo + "background-color"));
            page.Borders = borders.Read(properties) is { HasLines: true } box ? box : null;
            page.Columns = columns.Read(properties, new Twip(Math.Max(0, page.Width.Value - page.BoundMargins.Left.Value - page.Margins.Right.Value)));
            grids.Read(properties, page);
        }

        page.Usage = vocabulary.Usage.Value((string?)layout.Attribute(Style + "page-usage"));
        if (layout.Element(Style + "header-style")?.Element(Style + "header-footer-properties") is { } header)
        {
            page.Header.Spacing = measure.Twips((string?)header.Attribute(Fo + "margin-bottom")) ?? page.Header.Spacing;
            page.Header.MinimumHeight = Content(header, page.Header);
        }
        if (layout.Element(Style + "footer-style")?.Element(Style + "header-footer-properties") is { } footer)
        {
            page.Footer.Spacing = measure.Twips((string?)footer.Attribute(Fo + "margin-top")) ?? page.Footer.Spacing;
            page.Footer.MinimumHeight = Content(footer, page.Footer);
        }
    }

    private Twip Content(XElement properties, HeaderFooterContent region)
    {
        if (measure.Twips((string?)properties.Attribute(Fo + "min-height")) is not { } height) return region.MinimumHeight;
        region.DynamicSpacing = (string?)properties.Attribute(Style + "dynamic-spacing") == "true";
        region.DistanceWhenOff = measure.Twips((string?)properties.Attribute(Pt + "distance-when-off"));
        return new Twip(Math.Max(0, height.Value - region.Spacing.Value));
    }

    private Twip Margin(XElement properties, string name) =>
        measure.Twips((string?)properties.Attribute(Fo + name)) ?? measure.Twips((string?)properties.Attribute(Fo + "margin")) ?? Twip.Zero;

    private string? Name(XElement style, OdtReadContext context) =>
        (string?)style.Attribute(Style + "name") is { } encoded ? context.StyleNames.Resolve(encoded) : null;

    private string? Linked(XElement style, OdtReadContext context) =>
        ((string?)style.Attribute(Pt + "linked-style-name") ?? (string?)style.Attribute(Loext + "linked-style-name")) is { Length: > 0 } linked ? context.StyleNames.Resolve(linked) : null;

    private T Common<T>(T style, XElement element, OdtReadContext context) where T : DocumentStyle
    {
        style.ParentName = (string?)element.Attribute(Style + "parent-style-name") is { } parent ? context.StyleNames.Resolve(parent)
            : (string?)element.Attribute(Pt + "parent-name");
        style.DisplayName = (string?)element.Attribute(Pt + "display-name");
        style.Hidden = (string?)element.Attribute(Pt + "hidden") == "true" || (string?)element.Attribute(Style + "hidden") == "true";
        style.QuickStyle = (string?)element.Attribute(Pt + "quick-style") == "true";
        return style;
    }

    private ParagraphStyle ParagraphStyle(XElement element, string name, OdtReadContext context, Dictionary<string, double> relative)
    {
        var text = element.Element(Style + "text-properties");
        var reading = characters.Read(text, context.FontFaces);
        if (reading.RelativeSize is { } factor) relative["p:" + name] = factor;
        var paragraph = paragraphs.Read(element.Element(Style + "paragraph-properties"), text, context.Drawings);
        if ((string?)element.Attribute(Style + "master-page-name") is { Length: > 0 } master)
            paragraph = paragraph with { PageStyleName = context.PageNames.Resolve(master) };

        return Common(new ParagraphStyle(name)
        {
            Paragraph = paragraph,
            Character = reading.Properties,
            NextStyleName = (string?)element.Attribute(Style + "next-style-name") is { } next ? context.StyleNames.Resolve(next) : null,
            OutlineLevel = measure.Integer((string?)element.Attribute(Style + "default-outline-level")),
            ListStyleName = (string?)element.Attribute(Style + "list-style-name") is { Length: > 0 } list ? context.StyleNames.Resolve(list) : null,
            ListLevel = measure.Integer((string?)element.Attribute(Style + "list-level")),
            Category = vocabulary.Categories.Value((string?)element.Attribute(Style + "class")),
            LinkedStyleName = Linked(element, context),
        }, element, context);
    }

    private TableStyle TableStyle(XElement element, string name, OdtReadContext context) =>
        Common(new TableStyle(name)
        {
            Table = Regions(element, new TableProperties
            {
                Background = measure.Fill((string?)element.Element(Style + "table-properties")?.Attribute(Fo + "background-color")),
                BorderColor = measure.Color((string?)element.Attribute(Pt + "border-color")),
                BorderWidth = measure.Points((string?)element.Attribute(Pt + "border-width")),
                HeaderBackground = measure.Fill((string?)element.Attribute(Pt + "header-background")),
                HeaderBold = (string?)element.Attribute(Pt + "header-bold") is { } bold ? bold == "true" : null,
                BandBackground = measure.Fill((string?)element.Attribute(Pt + "band-background")),
                FirstBandBackground = measure.Fill((string?)element.Attribute(Pt + "first-band-background")),
                BandAxes = Enum.TryParse<TableBandAxes>((string?)element.Attribute(Pt + "band-axes"), true, out var bandAxes) ? bandAxes : null,
                FirstBandAxes = Enum.TryParse<TableBandAxes>((string?)element.Attribute(Pt + "first-band-axes"), true, out var firstAxes) ? firstAxes : null,
                CellPadding = measure.Points((string?)element.Attribute(Pt + "cell-padding")),
                VerticalCellPadding = measure.Points((string?)element.Attribute(Pt + "cell-padding-vertical")),
            EndCellPadding = measure.Points((string?)element.Attribute(Pt + "cell-padding-end")),
            BottomCellPadding = measure.Points((string?)element.Attribute(Pt + "cell-padding-bottom")),
                HeaderColor = measure.Fill((string?)element.Attribute(Pt + "header-color")),
                InnerLines = (string?)element.Attribute(Pt + "inner-lines") is { } inner ? inner == "true" : null,
            }),
        }, element, context);

    private TableProperties Regions(XElement element, TableProperties table)
    {
        foreach (var child in element.Elements(Pt + "table-region"))
        {
            if (_regionNames.Region((string?)child.Attribute(Pt + "region")) is not { } region) continue;
            table = table.WithRegion(region, new TableRegionFormat
            {
                Background = measure.Fill((string?)child.Attribute(Pt + "background")),
                Ink = measure.Fill((string?)child.Attribute(Pt + "color")),
                Bold = (string?)child.Attribute(Pt + "bold") is { } bold ? bold == "true" : null,
                Italic = (string?)child.Attribute(Pt + "italic") is { } italic ? italic == "true" : null,
                Font = (string?)child.Attribute(Pt + "font"),
                FontSize = measure.Points((string?)child.Attribute(Pt + "font-size")),
                Borders = child.Element(Style + "table-cell-properties") is { } cell ? borders.ReadSides(cell) : null,
            });
        }
        return table;
    }

    private ListStyle ListStyle(XElement element, string name, OdtReadContext context)
    {
        var levels = element.Elements()
            .Where(level => level.Name.LocalName.StartsWith("list-level-style-", StringComparison.Ordinal))
            .Select(level => (Number: measure.Integer((string?)level.Attribute(Text + "level")) ?? 1, Level: Level(level, context)))
            .Where(entry => entry.Number is >= 1 and <= PulseOffice.Documents.Styles.ListStyle.LevelCount)
            .GroupBy(entry => entry.Number)
            .OrderBy(group => group.Key)
            .Select(group => group.First().Level)
            .ToList();
        if (levels.Count == 0) levels.Add(new ListLevel(NumberFormat.Arabic));

        var style = new ListStyle(name, levels)
        {
            DisplayName = (string?)element.Attribute(Pt + "display-name"),
            ParentName = (string?)element.Attribute(Pt + "parent-name"),
            Hidden = (string?)element.Attribute(Pt + "hidden") == "true",
            NumberingStyle = (string?)element.Attribute(Pt + "numbering-style") == "true",
        };
        return style;
    }

    private ListLevel Level(XElement element, OdtReadContext context)
    {
        var bullet = element.Name.LocalName == "list-level-style-bullet";
        var image = element.Name.LocalName == "list-level-style-image";
        var picture = image ? pictures.Read(element, context.ReadBytes) : null;
        if (image && picture is null) context.Losses.Add(OdtReadLosses.PictureBullets);
        if (!bullet && !image && !numbers.Knows((string?)element.Attribute(Style + "num-format"), (string?)element.Attribute(Pt + "num-format"))) context.Losses.Add(OdtReadLosses.ListNumberFormats);
        var format = bullet ? NumberFormat.Bullet
            : element.Name.LocalName == "list-level-style-image" ? NumberFormat.Bullet
            : numbers.Value((string?)element.Attribute(Style + "num-format") ?? string.Empty, (string?)element.Attribute(Pt + "num-format"));
        var (indent, hanging) = Geometry(element.Element(Style + "list-level-properties"));
        var startText = bullet || image ? (string?)element.Attribute(Pt + "start-value") : (string?)element.Attribute(Text + "start-value");
        var displayText = bullet || image ? (string?)element.Attribute(Pt + "display-levels") : (string?)element.Attribute(Text + "display-levels");
        var characterStyle = (string?)element.Attribute(Text + "style-name") ?? (string?)element.Attribute(Pt + "style-name");

        return new ListLevel(format)
        {
            Prefix = (string?)element.Attribute(Style + "num-prefix") ?? string.Empty,
            Suffix = (string?)element.Attribute(Style + "num-suffix") ?? string.Empty,
            Bullet = (string?)element.Attribute(Pt + "bullet-empty") == "true" ? string.Empty : (string?)element.Attribute(Text + "bullet-char") ?? (string?)element.Attribute(Pt + "bullet-char") ?? "•",
            StartAt = Math.Clamp(measure.Integer(startText) ?? 1, 0, ushort.MaxValue),
            DisplayLevels = Math.Clamp(measure.Integer(displayText) ?? 1, 1, PulseOffice.Documents.Styles.ListStyle.LevelCount),
            Legal = !bullet && !image && (string?)element.Attribute(Pt + "legal") == "true",
            Separator = (string?)element.Attribute(Pt + "level-separator") ?? ".",
            Separators = Gaps(element),
            Indent = indent,
            Hanging = hanging,
            Follow = Follow(element.Element(Style + "list-level-properties")),
            Alignment = NumberAlignment((string?)element.Element(Style + "list-level-properties")?.Attribute(Fo + "text-align")),
            RestartAfter = measure.Integer((string?)element.Attribute(Pt + "restart-after")) is { } after ? Math.Clamp(after, 0, PulseOffice.Documents.Styles.ListStyle.LevelCount) : null,
            CharacterStyleName = characterStyle is { Length: > 0 } character ? context.StyleNames.Resolve(character) : null,
            Picture = picture,
            BulletFont = bullet ? BulletFont(element, context) : null,
        };
    }

    private static string? BulletFont(XElement level, OdtReadContext context)
    {
        var properties = level.Element(Style + "text-properties");
        var family = ((string?)properties?.Attribute(Fo + "font-family"))?.Trim().Trim('\'', '"');
        if (family is { Length: > 0 }) return family;
        return (string?)properties?.Attribute(Style + "font-name") is { Length: > 0 } name ? context.FontFaces.GetValueOrDefault(name, name) : null;
    }

    private IReadOnlyList<string> Gaps(XElement element)
    {
        var gaps = element.Elements(Pt + "level-gap").Select(gap => (string?)gap.Attribute(Pt + "separator") ?? ".").ToArray();
        return gaps.Length == 0 ? [] : gaps;
    }

    private static ListNumberAlignment NumberAlignment(string? value) => value switch
    {
        "end" or "right" => ListNumberAlignment.Right,
        "center" => ListNumberAlignment.Center,
        _ => ListNumberAlignment.Left,
    };

    private ListLabelFollow Follow(XElement? properties) =>
        (string?)properties?.Element(Style + "list-level-label-alignment")?.Attribute(Text + "label-followed-by") switch
        {
            "space" => ListLabelFollow.Space,
            "nothing" => ListLabelFollow.Nothing,
            _ => ListLabelFollow.Tab,
        };

    private (double Indent, double Hanging) Geometry(XElement? properties)
    {
        if (properties?.Element(Style + "list-level-label-alignment") is { } alignment)
        {
            var hanging = -(measure.Points((string?)alignment.Attribute(Fo + "text-indent")) ?? -18);
            return ((measure.Points((string?)alignment.Attribute(Fo + "margin-left")) ?? 0) - hanging, hanging);
        }

        var before = measure.Points((string?)properties?.Attribute(Text + "space-before")) ?? 0;
        var label = measure.Points((string?)properties?.Attribute(Text + "min-label-width")) ?? 18;
        return (before, label);
    }

    private NoteSeparator Separator(XElement rule)
    {
        var defaults = new NoteSeparator();
        var relative = (string?)rule.Attribute(Style + "rel-width") is { } percent
            && double.TryParse(percent.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value / 100, 0, 1) : defaults.RelativeLength;
        var thickness = (string?)rule.Attribute(Style + "line-style") == "none" ? 0 : measure.Points((string?)rule.Attribute(Style + "width")) ?? defaults.Thickness;
        return new NoteSeparator
        {
            RelativeLength = Settled(relative, defaults.RelativeLength),
            Thickness = Settled(Math.Max(0, thickness), defaults.Thickness),
            SpaceBefore = Settled(Math.Max(0, measure.Points((string?)rule.Attribute(Style + "distance-before-sep")) ?? defaults.SpaceBefore), defaults.SpaceBefore),
            SpaceAfter = Settled(Math.Max(0, measure.Points((string?)rule.Attribute(Style + "distance-after-sep")) ?? defaults.SpaceAfter), defaults.SpaceAfter),
        };
    }

    private double Settled(double value, double standard) => Math.Abs(value - standard) < SeparatorTolerance ? standard : value;

    private const double SeparatorTolerance = 0.01;

    private NotePlacement FootnotePlacement(string? position) => position switch
    {
        "text" => NotePlacement.BelowText,
        "section" => NotePlacement.SectionEnd,
        "document" => NotePlacement.DocumentEnd,
        _ => NotePlacement.PageBottom,
    };

    private NoteSettings Notes(XElement element, OdtReadContext context) => new()
    {
        FormatName = (string?)element.Attribute(Style + "num-format") ?? "1",
        StartAt = Math.Clamp(measure.Integer((string?)element.Attribute(Text + "start-value")) ?? 0, 0, ushort.MaxValue) + 1,
        Restart = (string?)element.Attribute(Pt + "start-numbering-at") == "section" ? NoteNumbering.Section : vocabulary.Restart.Value((string?)element.Attribute(Text + "start-numbering-at")),
        CitationStyleName = (string?)element.Attribute(Text + "citation-style-name") is { Length: > 0 } citation ? context.StyleNames.Resolve(citation) : null,
        ParagraphStyleName = (string?)element.Attribute(Text + "default-style-name") is { Length: > 0 } paragraph ? context.StyleNames.Resolve(paragraph) : null,
        ContinuationForward = element.Element(Text + "note-continuation-notice-forward")?.Value is { Length: > 0 } forward ? forward : null,
        ContinuationBackward = element.Element(Text + "note-continuation-notice-backward")?.Value is { Length: > 0 } backward ? backward : null,
    };

    private void Resolve(StyleSheet sheet, Dictionary<string, double> relative)
    {
        if (relative.Count == 0) return;
        var resolver = new StyleResolver();
        foreach (var style in sheet.Paragraph.All.OrderBy(style => Depth(sheet, style)))
        {
            if (!relative.TryGetValue("p:" + style.Name, out var factor)) continue;
            var parentSize = resolver.ResolveParagraphStyle(sheet, style.ParentName ?? string.Empty).Character.FontSize ?? sheet.DefaultCharacter.FontSize ?? 12;
            if (style.ParentName is null) parentSize = sheet.DefaultCharacter.FontSize ?? 12;
            style.Character = style.Character with { FontSize = Math.Round(parentSize * factor, 2) };
        }
        foreach (var style in sheet.Character.All)
            if (relative.TryGetValue("c:" + style.Name, out var factor))
                style.Character = style.Character with { FontSize = Math.Round((sheet.DefaultCharacter.FontSize ?? 12) * factor, 2) };
    }

    private int Depth(StyleSheet sheet, ParagraphStyle style)
    {
        var depth = 0;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var current = style; current?.ParentName is { } parent && seen.Add(parent) && depth < 64; current = sheet.Paragraph.Find(parent)) depth++;
        return depth;
    }
}
