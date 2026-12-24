using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IThemeColourFollower
{
    SlideElement Recoloured(SlideElement element, ITextTheme theme);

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

    private EmbeddedObject Recoloured(EmbeddedObject content, ITextTheme theme)
    {
        switch (content)
        {
            case ShapeObject shape:
                return Recoloured(shape.Style, theme) is var style && ReferenceEquals(style, shape.Style) ? shape : shape with { Style = style };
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

    private ShapeStyle Recoloured(ShapeStyle style, ITextTheme theme)
    {
        var fill = colours.Recoloured(style.Fill, theme);
        var line = style.Line.Theme is { } link && link.Describes(style.Line.ColorHex) && colours.Followed(link, theme) is var followed && !followed.Describes(style.Line.ColorHex)
            ? style.Line with { ColorHex = followed.ResolvedHex, Theme = followed }
            : style.Line;
        return ReferenceEquals(fill, style.Fill) && ReferenceEquals(line, style.Line) ? style : style with { Fill = fill, Line = line };
    }
}
