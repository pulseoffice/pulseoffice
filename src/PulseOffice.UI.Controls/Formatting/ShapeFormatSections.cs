using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Fills;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Formatting;

public sealed class ShapeFormatSections(
    IShapeStyling styling,
    ITextCatalog texts,
    Fonts.IFontPickerFactory fonts,
    IFillEditors fills,
    Objects.IRasterImageFiles? images = null) : IFormatSectionProvider
{

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target.Content is PulseOffice.Drawing.Assets.RasterImageObject)
        {
            yield return new FormatSection("line", () => Framed(target).Line());
            yield return new FormatSection("effects", () => Framed(target).Effects());
            yield break;
        }
        if (target.Content is not { } content || styling.Editable(content) is null) yield break;

        yield return new FormatSection("fill", () => Build(target).Fill());
        yield return new FormatSection("line", () => Build(target).Line());
        yield return new FormatSection("effects", () => Build(target).Effects());
        if (target is not IBackdropFormatTarget) yield return new FormatSection("text", () => Build(target).Text());
    }

    private ShapeStyleSections Framed(IFormatTarget target)
    {
        StyledOutline Current() => new(new PulseOffice.Drawing.Shapes.ShapeOutline([]),
            target.Content is PulseOffice.Drawing.Assets.RasterImageObject image ? image.Frame : PulseOffice.Drawing.Assets.RasterImageObject.Unframed);
        return new ShapeStyleSections(texts, fonts, fills, images, Current,
            (field, change) => target.ChangeContent(field, content =>
                content is PulseOffice.Drawing.Assets.RasterImageObject image
                    ? image with { Frame = change(new StyledOutline(new PulseOffice.Drawing.Shapes.ShapeOutline([]), image.Frame)).Style with { Fill = PulseOffice.Drawing.Shapes.ShapeFill.None } }
                    : content),
            withContentFields: false);
    }

    private ShapeStyleSections Build(IFormatTarget target)
    {
        var fallback = styling.Editable(target.Content!)!;
        StyledOutline Current() => target.Content is { } live && styling.Editable(live) is { } editable ? editable : fallback;
        return new ShapeStyleSections(texts, fonts, fills, images, Current,
            (field, change) => target.ChangeContent(field, content =>
                styling.Editable(content) is { } editable && styling.Apply(content, change(editable)) is { } restyled ? restyled : content),
            withContentFields: false);
    }
}
