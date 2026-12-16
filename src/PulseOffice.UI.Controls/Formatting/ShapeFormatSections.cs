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
    Objects.IRasterImageFiles? images = null,
    InterfaceDensity density = InterfaceDensity.Compact) : IFormatSectionProvider
{
    private readonly DesignTokens.Metrics _metrics = DesignTokens.For(density);

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target.Content is not { } content || styling.Editable(content) is null) yield break;

        yield return new FormatSection("fill", () => Build(target).Fill());
        yield return new FormatSection("line", () => Build(target).Line());
        yield return new FormatSection("effects", () => Build(target).Effects());
        yield return new FormatSection("text", () => Build(target).Text());
    }

    private ShapeStyleSections Build(IFormatTarget target)
    {
        var fallback = styling.Editable(target.Content!)!;
        StyledOutline Current() => target.Content is { } live && styling.Editable(live) is { } editable ? editable : fallback;
        return new ShapeStyleSections(texts, fonts, fills, images, _metrics, Current,
            (field, change) => target.ChangeContent(field, content =>
                styling.Editable(content) is { } editable && styling.Apply(content, change(editable)) is { } restyled ? restyled : content),
            withContentFields: false);
    }
}
