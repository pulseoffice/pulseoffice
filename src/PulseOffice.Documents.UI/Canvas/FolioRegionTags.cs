using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Localization;

namespace PulseOffice.Documents.UI.Canvas;

public sealed record RegionOffer(int Page, bool Header, Rect Button, bool Existing = false, string Label = "", double FontSize = 11, bool Blank = false);

public interface IFolioRegionTags
{
    RegionOffer? Offer(FolioEditor editor, IReadOnlyList<PageSlot> slots, double scale, Point point, PulseOffice.UI.Theming.DesignTokens.Metrics? metrics = null);

    void Paint(DrawingContext context, RegionOffer offer, PageSlot slot, IBrush accent);
}

public sealed class FolioRegionTags(IFolioViewLayout view, ITextCatalog texts, IFolioStyleNames names, IFolioHeaderTarget headers) : IFolioRegionTags
{
    private const double TagHeight = 22;

    public RegionOffer? Offer(FolioEditor editor, IReadOnlyList<PageSlot> slots, double scale, Point point, PulseOffice.UI.Theming.DesignTokens.Metrics? metrics = null)
    {
        var sizes = metrics ?? PulseOffice.UI.Theming.DesignTokens.For(PulseOffice.UI.Theming.InterfaceDensity.Compact);
        var fontSize = sizes.FontSize - 1;
        var height = Math.Max(sizes.Scaled(TagHeight), sizes.TargetHeight);
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(slots);
        if (!view.HeaderFooterMenu || view.ModeOf(editor) != FolioViewMode.Print || editor.Gate.DocumentLocked() || editor.SelectedObjectIds.Count > 0) return null;
        if (slots.FirstOrDefault(slot => slot.Contains(point.X, point.Y)) is not { } slot || slot.Index >= editor.DisplayLayout.Pages.Count) return null;
        var page = editor.DisplayLayout.Pages[slot.Index];
        if (editor.Document.Styles.Page.Find(page.StyleName) is not { } style) return null;
        var y = (point.Y - slot.Y) / scale;
        var header = y < page.Content.Y;
        if (!header && y <= page.Content.Bottom) return null;
        var region = header ? style.Header : style.Footer;
        var label = region.Enabled
            ? texts.Format(header ? "folio.region.headerTag" : "folio.region.footerTag", Title(editor, style, region, slot.Index)) + " ▾"
            : texts[header ? "folio.region.addHeader" : "folio.region.addFooter"];
        var width = Math.Max(sizes.Scaled(150), Text(label, LabelInk, fontSize).Width + sizes.Scaled(24));
        var edge = header ? page.Content.Y : page.Content.Bottom;
        var top = slot.Y + edge * scale - (header ? height + 4 : -4);
        return new RegionOffer(slot.Index, header, new Rect(slot.X + page.Content.X * scale, top, width, height), region.Enabled, label, fontSize,
            region.Enabled && !headers.OnPage(editor, style, region, slot.Index).Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().Any());
    }

    private string Title(FolioEditor editor, PulseOffice.Documents.Styles.PageStyle style, PulseOffice.Documents.Styles.HeaderFooterContent region, int index)
    {
        var shown = headers.OnPage(editor, style, region, index);
        var title = names.Title(style);
        if (ReferenceEquals(shown, region.Default)) return title;
        return texts.Format(ReferenceEquals(shown, region.First) ? "folio.region.variant.first" : "folio.region.variant.even", title);
    }

    public void Paint(DrawingContext context, RegionOffer offer, PageSlot slot, IBrush accent)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(offer);
        ArgumentNullException.ThrowIfNull(slot);
        var lineY = offer.Header ? offer.Button.Bottom + 4 : offer.Button.Top - 4;
        context.DrawLine(new Pen(accent, 1, new DashStyle([4, 3], 0)), new Point(slot.X, lineY), new Point(slot.X + slot.Width, lineY));
        context.DrawRectangle(accent, null, offer.Button, offer.Button.Height / 2, offer.Button.Height / 2);
        var label = Text(offer.Label, LabelInk, offer.FontSize);
        context.DrawText(label, new Point(offer.Button.X + (offer.Button.Width - label.Width) / 2, offer.Button.Y + (offer.Button.Height - label.Height) / 2));
    }

    private static readonly IBrush LabelInk = new SolidColorBrush(Color.Parse(PulseOffice.UI.Theming.Palette.OnAccent));

    private static FormattedText Text(string text, IBrush ink, double size) =>
        new(text, CultureInfo.CurrentUICulture, ReadingDirection.Of(text), Typeface.Default, size, ink);
}
