using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioRegionEntry
{
    bool Enter(FolioEditor editor, int pageIndex, bool header);
}

public sealed class FolioRegionEntry(IFolioHeaderTarget headers, IStyleEditing styles) : IFolioRegionEntry
{
    public bool Enter(FolioEditor editor, int pageIndex, bool header)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (pageIndex < 0 || pageIndex >= editor.Layout.Pages.Count) return false;
        var name = editor.Layout.Pages[pageIndex].StyleName;
        if (editor.Document.Styles.Page.Find(name) is not { } style) return false;
        HeaderFooterContent Region(PageStyle page) => header ? page.Header : page.Footer;
        if (!Region(style).Enabled) return false;
        var target = headers.OnPage(editor, style, Region(style), pageIndex);
        if (!target.Blocks.OfType<ParagraphBlock>().Any())
        {
            var variant = Variant(Region(style), target);
            editor.Change(() => styles.Change(editor.Document, editor.History, editor.Document.Styles.Page, name, changed =>
            {
                if (variant(Region(changed)) is { } container && !container.Blocks.OfType<ParagraphBlock>().Any())
                    container.Add(new ParagraphBlock(editor.Document.NextId("p"), string.Empty, header ? DefaultStyleNames.Header : DefaultStyleNames.Footer));
            }, header ? "folio.page.header" : "folio.page.footer"));
            if (editor.Document.Styles.Page.Find(name) is not { } refreshed) return false;
            target = variant(Region(refreshed)) ?? target;
        }
        if (target.Blocks.OfType<ParagraphBlock>().LastOrDefault() is not { } last) return false;
        var end = new DocumentPosition(last.Id, last.Length);
        editor.Select(end, end);
        editor.RegionPage = pageIndex;
        return true;
    }

    private static Func<HeaderFooterContent, BlockContainer?> Variant(HeaderFooterContent region, BlockContainer target) =>
        ReferenceEquals(target, region.First) ? content => content.First
        : ReferenceEquals(target, region.Even) ? content => content.Even
        : content => content.Default;
}
