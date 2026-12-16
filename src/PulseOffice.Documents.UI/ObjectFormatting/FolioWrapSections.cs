using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using PulseOffice.UI.Theming;

namespace PulseOffice.Documents.UI.ObjectFormatting;

public sealed record FolioWrapOptions(bool? Contour, bool FirstParagraph, bool Background, Margins Spacing);

public sealed class FolioWrapSections(ITextCatalog texts, InterfaceDensity density = InterfaceDensity.Compact, IFormatFields? fields = null) : IFormatSectionProvider
{
    private readonly IFormatFields _fields = fields ?? new FormatFields(texts, DesignTokens.For(density));

    public IEnumerable<FormatSection> Sections(IFormatTarget target)
    {
        if (target is FolioFormatTarget { Wrapping: not null } folio) yield return new FormatSection("wrapOptions", () => Wrapping(folio));
    }

    private Avalonia.Controls.Control Wrapping(FolioFormatTarget target)
    {
        var panel = _fields.Section();
        var options = target.Wrapping!;
        if (options.Contour is { } contour)
            panel.Children.Add(_fields.Check("command.folio.object.wrap.contour.title", contour, target.ChangeContour));
        panel.Children.Add(_fields.Check("command.folio.object.wrap.firstParagraph.title", options.FirstParagraph,
            value => target.ChangeWrapping("firstParagraph", item => item.WrapFirstParagraph = value)));
        panel.Children.Add(_fields.Check("command.folio.object.wrap.background.title", options.Background,
            value => target.ChangeWrapping("background", item => item.InBackground = value)));
        void Spacing(string field, string labelKey, Twip current, Func<Margins, Twip, Margins> change) =>
            panel.Children.Add(_fields.Number(labelKey, Math.Round(current.ToPoints(), 1), 0, 200,
                value => target.ChangeWrapping(field, item => item.WrapSpacing = change(item.WrapSpacing, Twip.FromPoints(value))), "pt"));
        Spacing("spacingLeft", "folio.object.spacing.left", options.Spacing.Left, (margins, value) => margins with { Left = value });
        Spacing("spacingRight", "folio.object.spacing.right", options.Spacing.Right, (margins, value) => margins with { Right = value });
        Spacing("spacingTop", "folio.object.spacing.top", options.Spacing.Top, (margins, value) => margins with { Top = value });
        Spacing("spacingBottom", "folio.object.spacing.bottom", options.Spacing.Bottom, (margins, value) => margins with { Bottom = value });
        return panel;
    }
}
