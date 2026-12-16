using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;

namespace PulseOffice.Sheets.UI.Conditional;

public sealed record ConditionalRibbonThumbnail(ConditionalRule Rule) : RibbonThumbnail;

public sealed class ConditionalRibbonThumbnailPainter(ConditionalPainting painting, ITextCatalog texts) : IRibbonThumbnailPainter
{
    public bool Accepts(RibbonThumbnail thumbnail) => thumbnail is ConditionalRibbonThumbnail;

    public Control Paint(RibbonThumbnail thumbnail, double width, double height) =>
        new ConditionalRulePreview(painting, texts["conditional.sample"])
        {
            Rule = ((ConditionalRibbonThumbnail)thumbnail).Rule,
            Width = width,
            Height = height,
        };
}
