using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IThemeColourFollower
{
    SlideElement Recoloured(SlideElement element, ITextTheme theme);

    SlideMaster Recoloured(SlideMaster master, ITextTheme theme);

    ObjectElement New(ObjectElement element, ITextTheme theme);
}

public sealed class ThemeColourFollower(IThemeColours colours) : IThemeColourFollower
{
    private readonly ColourModifier _outline = new("lumMod", 60000);

    public ThemeColourFollower() : this(new ThemeColours())
    {
    }

    public ObjectElement New(ObjectElement element, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        return element.Content switch
        {
            ShapeObject shape when NewShape(shape.Style, theme) is var style && !ReferenceEquals(style, shape.Style) => element with { Content = shape with { Style = style } },
            FreeformObject freeform when NewShape(freeform.Style, theme) is var drawn && !ReferenceEquals(drawn, freeform.Style) => element with { Content = freeform with { Style = drawn } },
            ConnectorObject connector when connector.Style.Line == ShapeLine.Default => element with { Content = connector with { Style = connector.Style with { Line = NewShape(connector.Style, theme).Line } } },
            _ => element,
        };
    }

    private ShapeStyle NewShape(ShapeStyle style, ITextTheme theme)
    {
        if (style.Fill == ShapeFill.Default)
        {
            var link = colours.Linked(theme, ColorRole.Accent1);
            style = style with { Fill = style.Fill with { ColorHex = link.ResolvedHex, Theme = link } };
        }
        if (style.Line == ShapeLine.Default)
        {
            var link = colours.Linked(theme, ColorRole.Accent1, _outline);
            style = style with { Line = style.Line with { ColorHex = link.ResolvedHex, Theme = link } };
        }
        return style;
    }

    public SlideElement Recoloured(SlideElement element, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(theme);
        return element switch
        {
            ObjectElement placed when Recoloured(placed.Content, theme) is var content && !ReferenceEquals(content, placed.Content) => placed with { Content = content },
            TextElement { Backdrop: { } backdrop } text when Recoloured(backdrop.Style, theme) is var style && !ReferenceEquals(style, backdrop.Style) =>
                text with { Backdrop = backdrop with { Style = style } },
            _ => element,
        };
    }

    public SlideMaster Recoloured(SlideMaster master, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(master);
        ArgumentNullException.ThrowIfNull(theme);
        IReadOnlyList<SlideElement> Followed(IReadOnlyList<SlideElement> objects)
        {
            var recoloured = objects.Select(element => Recoloured(element, theme)).ToList();
            return recoloured.Zip(objects).All(pair => ReferenceEquals(pair.First, pair.Second)) ? objects : recoloured;
        }
        return master with
        {
            Objects = Followed(master.Objects),
            Layouts = [.. master.Layouts.Select(layout => Followed(layout.Objects) is var objects && ReferenceEquals(objects, layout.Objects) ? layout : layout with { Objects = objects })],
        };
    }

    private EmbeddedObject Recoloured(EmbeddedObject content, ITextTheme theme)
    {
        switch (content)
        {
            case ShapeObject shape:
                var style = Recoloured(shape.Style, theme);
                var stale = shape.Runs?.Any(run => run.Theme is { } own && own.Describes(run.ColorHex) && !colours.Followed(own, theme).Describes(run.ColorHex)) == true;
                if (ReferenceEquals(style, shape.Style) && !stale) return shape;
                return shape with { Style = style, Runs = stale ? [.. shape.Runs!.Select(run => Recoloured(run, theme))] : shape.Runs };
            case FreeformObject freeform:
                return Recoloured(freeform.Style, theme) is var drawn && ReferenceEquals(drawn, freeform.Style) ? freeform : freeform with { Style = drawn };
            case ConnectorObject connector:
                return Recoloured(connector.Style, theme) is var joined && ReferenceEquals(joined, connector.Style) ? connector : connector with { Style = joined };
            case ShapeGroupObject group:
                var children = group.Children.Select(child => Recoloured(child.Content, theme) is var inner && ReferenceEquals(inner, child.Content) ? child : child with { Content = inner }).ToList();
                return children.Zip(group.Children).All(pair => ReferenceEquals(pair.First, pair.Second)) ? group : group with { Children = children };
            default:
                return content;
        }
    }

    private ShapeTextRun Recoloured(ShapeTextRun run, ITextTheme theme) =>
        run.Theme is { } link && link.Describes(run.ColorHex) && colours.Followed(link, theme) is var followed ? run with { ColorHex = followed.ResolvedHex, Theme = followed } : run;

    private ShapeStyle Recoloured(ShapeStyle style, ITextTheme theme)
    {
        var fill = colours.Recoloured(style.Fill, theme);
        var line = style.Line.Theme is { } link && link.Describes(style.Line.ColorHex) && colours.Followed(link, theme) is var followed && !followed.Describes(style.Line.ColorHex)
            ? style.Line with { ColorHex = followed.ResolvedHex, Theme = followed }
            : style.Line;
        var text = style.Text.Theme is { } ink && ink.Describes(style.Text.ColorHex) && colours.Followed(ink, theme) is var inked && !inked.Describes(style.Text.ColorHex)
            ? style.Text with { ColorHex = inked.ResolvedHex, Theme = inked }
            : style.Text;
        return ReferenceEquals(fill, style.Fill) && ReferenceEquals(line, style.Line) && ReferenceEquals(text, style.Text) ? style : style with { Fill = fill, Line = line, Text = text };
    }
}
