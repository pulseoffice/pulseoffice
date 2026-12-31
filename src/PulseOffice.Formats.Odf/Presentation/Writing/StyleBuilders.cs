using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf;

internal sealed class PageStyleBuilder(OdfUnits units, SmilTransitionMapper transitions) : OdpXml
{
    public string Build(Slide slide, int number, OdpWriteSession session)
    {
        var properties = slide.BackgroundImage is { } image
            ? ImageFill(image, slide.BackgroundLayout, number, session)
            : new XElement(Style + "drawing-page-properties",
                new XAttribute(Draw + "fill", "solid"),
                new XAttribute(Draw + "fill-color", units.Hex(Background(session.Deck, slide))));
        if (slide.BackgroundImage is null && slide.BackgroundFill is { } fill)
        {
            properties.Attribute(Draw + "fill")?.Remove();
            properties.Attribute(Draw + "fill-color")?.Remove();
            session.ShapeStyles.WriteFill(properties, $"bgfill{number}", fill);
        }
        else if (slide.BackgroundImage is null && Background(session.Deck, slide) >> 24 is var alpha and < 255)
            properties.Add(new XAttribute(Draw + "opacity", $"{Math.Round(alpha / 2.55, 1).ToString(CultureInfo.InvariantCulture)}%"));

        Transition(properties, slide.Transition);
        if (slide.Hidden) properties.Add(new XAttribute(Presentation + "visibility", "hidden"));
        if (!slide.ShowMasterBackground) properties.Add(new XAttribute(Presentation + "background-visible", "false"));
        if (!slide.ShowMasterObjects) properties.Add(new XAttribute(Presentation + "background-objects-visible", "false"));
        if (session.Deck.HeaderFooter.Any || slide.HeaderFooter is not null) new OdfHeaderFooter().Display(properties, session.Deck.HeaderFooter, slide, new OdpChromeFrames().Own(slide, session.Deck.HeaderFooter, session.Deck.MasterOf(slide).Elements));

        var name = $"dp{number}";
        session.AddStyle(new XElement(Style + "style",
            new XAttribute(Style + "name", name),
            new XAttribute(Style + "family", "drawing-page"),
            properties));
        return name;
    }

    private readonly OdfImageTone _tones = new();

    private XElement ImageFill(PulseOffice.Drawing.Assets.RasterImageObject image, BackgroundImageLayout layout, int number, OdpWriteSession session)
    {
        var path = $"Pictures/bg_{number}.{units.Images.Extension(image.MediaType)}";
        session.AddMedia(path, image.Data.ToArray(), image.MediaType);

        var properties = new XElement(Style + "drawing-page-properties",
            new XAttribute(Draw + "fill", "bitmap"),
            new XAttribute(Draw + "fill-image-name", session.AddFillImage($"bgimg{number}", path)),
            new XAttribute(Style + "repeat", layout.Mode switch
            {
                BackgroundImageMode.Tile => "repeat",
                BackgroundImageMode.Natural => "no-repeat",
                _ => "stretch",
            }));
        if (layout.Width.Value > 0) properties.Add(new XAttribute(Draw + "fill-image-width", $"{Math.Round(layout.Width.ToCentimeters(), 3).ToString(CultureInfo.InvariantCulture)}cm"));
        if (layout.Height.Value > 0) properties.Add(new XAttribute(Draw + "fill-image-height", $"{Math.Round(layout.Height.ToCentimeters(), 3).ToString(CultureInfo.InvariantCulture)}cm"));
        if (layout.Opacity < 1) properties.Add(new XAttribute(Draw + "opacity", $"{Math.Round(layout.Opacity * 100, 1).ToString(CultureInfo.InvariantCulture)}%"));
        _tones.WriteBackground(properties, image.Tone);
        return properties;
    }

    private uint Background(PulseOffice.Presentations.Presentation deck, Slide slide) =>
        slide.Background ?? (slide.ShowMasterBackground ? deck.MasterOf(slide).BackgroundOf(deck.ThemeOf(slide), slide) : 0xFFFFFFFFu);

    private void Transition(XElement properties, SlideTransition transition)
    {
        if (transition.IsEmpty) return;

        if (!transition.IsNone)
        {
            var smil = transitions.ToSmil(transition);
            properties.Add(new XAttribute(Smil + "type", smil.Type));
            properties.Add(new XAttribute(Smil + "subtype", smil.Subtype));
            if (smil.Reverse) properties.Add(new XAttribute(Smil + "direction", "reverse"));
            if (smil.PassesThroughColor) properties.Add(new XAttribute(Smil + "fadeColor", smil.FadeColor ?? SmilTransition.Black));
            properties.Add(new XAttribute(Smil + "dur", units.Seconds(transition.DurationMs)));
            if (transitions.ExtensionKind(transition) is { } kind)
                properties.Add(new XAttribute(XNamespace.Xmlns + "pulsetransition", transitions.ExtensionNamespace.NamespaceName),
                    new XAttribute(transitions.ExtensionNamespace + "kind", kind));
        }

        if (transition.AdvancesAfterTime)
        {
            properties.Add(new XAttribute(Presentation + "transition-type", "automatic"));
            properties.Add(new XAttribute(Presentation + "duration", units.XmlDuration(transition.AdvanceAfterMs)));
            if (transition.Advance == AdvanceMode.OnClickOrAfterTime)
            {
                if (properties.Attribute(XNamespace.Xmlns + "pulsetransition") is null)
                    properties.Add(new XAttribute(XNamespace.Xmlns + "pulsetransition", transitions.ExtensionNamespace.NamespaceName));
                properties.Add(new XAttribute(transitions.ExtensionNamespace + "advance-on-click", "true"));
            }
        }
        else
        {
            properties.Add(new XAttribute(Presentation + "transition-type", "manual"));
            if (transition.Advance == AdvanceMode.TriggerOnly)
            {
                if (properties.Attribute(XNamespace.Xmlns + "pulsetransition") is null)
                    properties.Add(new XAttribute(XNamespace.Xmlns + "pulsetransition", transitions.ExtensionNamespace.NamespaceName));
                properties.Add(new XAttribute(transitions.ExtensionNamespace + "advance-on-click", "false"));
            }
        }

        var hasSound = !string.IsNullOrEmpty(transition.SoundPath);
        if (hasSound && transition.LoopSoundUntilNext || !hasSound && transition.StopPreviousSound)
        {
            if (properties.Attribute(XNamespace.Xmlns + "pulsetransition") is null)
                properties.Add(new XAttribute(XNamespace.Xmlns + "pulsetransition", transitions.ExtensionNamespace.NamespaceName));
            properties.Add(new XAttribute(transitions.ExtensionNamespace + (hasSound ? "loop-sound" : "stop-sound"), "true"));
        }

        if (hasSound)
            properties.Add(new XElement(Presentation + "sound",
                new XAttribute(Xlink + "href", transition.SoundPath!),
                new XAttribute(Presentation + "play-full", transition.SoundPlaysToEnd || transition.LoopSoundUntilNext ? "true" : "false")));
    }
}

internal sealed class SeedStyleBuilder(OdfUnits units, OdfTextFrameWriter frames) : OdpXml
{
    private const string Bullet = "sdBullet";

    public IEnumerable<XElement> Build(IReadOnlyList<(SlideMaster Master, Theme Theme, string Prefix)> masters)
    {
        var anyBullet = false;
        var names = new OdfSeedNames();
        foreach (var (master, theme, prefix) in masters)
        {
            var firsts = master.Layouts.DistinctBy(layout => layout.Kind).ToHashSet(ReferenceEqualityComparer.Instance);
            foreach (var layout in master.Layouts)
            {
                var seen = new Dictionary<PlaceholderRole, int>();
                foreach (var placeholder in layout.Placeholders)
                {
                    anyBullet |= placeholder.Seed.Bullet;
                    var occurrence = seen[placeholder.Role] = seen.GetValueOrDefault(placeholder.Role) + 1;
                    var name = firsts.Contains(layout)
                        ? names.Of(prefix, layout.Kind, placeholder.Role, occurrence)
                        : names.OfLayout(master.Id, layout.Id, placeholder.Role, occurrence);
                    yield return SeedStyle(name, placeholder, theme);
                }
            }
        }

        if (anyBullet)
            yield return new XElement(Text + "list-style",
                new XAttribute(Style + "name", Bullet),
                new XElement(Text + "list-level-style-bullet",
                    new XAttribute(Text + "level", "1"),
                    new XAttribute(Text + "bullet-char", "•"),
                    new XElement(Style + "list-level-properties",
                        new XAttribute(Text + "space-before", units.Pt(0)),
                        new XAttribute(Text + "min-label-width", units.Pt(TextParagraph.BulletHangingPoints)))));
    }

    private readonly PulseOffice.Text.Rich.Bidi.AlignMirroring _aligns = new();

    private XElement SeedStyle(string name, PlaceholderTemplate placeholder, Theme theme)
    {
        var seed = placeholder.Seed;
        var mirrored = seed.Direction == PulseOffice.Text.Rich.Bidi.TextDirection.RightToLeft;
        var layout = new XElement(Style + "paragraph-properties", new XAttribute(Fo + "text-align", units.Align(_aligns.Physical(seed.Align, seed.Direction))));
        if (seed.Direction is not null) layout.Add(new XAttribute(Style + "writing-mode", mirrored ? "rl-tb" : "lr-tb"));
        if (seed.Bullet) layout.Add(new XAttribute(Style + "list-style-name", Bullet));
        layout.Add(frames.Indents(seed).Select(indent => mirrored && indent.Name == Fo + "margin-left" ? new XAttribute(Fo + "margin-right", indent.Value) : indent));

        return new XElement(Style + "style",
            new XAttribute(Style + "name", name),
            new XAttribute(Style + "family", "presentation"),
            new XElement(Style + "graphic-properties", frames.Attributes(placeholder.Frame, placeholder.Bounds.Height)),
            layout,
            new XElement(Style + "text-properties",
                new XAttribute(Fo + "font-size", units.Pt(seed.FontSize)),
                new XAttribute(Fo + "font-weight", seed.Bold ? "bold" : "normal"),
                new XAttribute(Fo + "font-style", seed.Italic ? "italic" : "normal"),
                new XAttribute(Fo + "font-family", seed.MajorFont ? theme.Fonts.Major : theme.Fonts.Minor),
                placeholder.IsChrome && seed is { Color: null, ColorRole: null } ? null : new XAttribute(Fo + "color", units.Hex(seed.Color ?? theme.Colors.Resolve(seed.ColorRole ?? ColorRole.Text))),
                seed.Color is null && seed.ColorRole is { } role ? new XAttribute(SeedRole, role.ToString()) : null));
    }

    public static readonly XName SeedRole = XNamespace.Get("urn:pulseoffice:presentation-master") + "color-role";
}
