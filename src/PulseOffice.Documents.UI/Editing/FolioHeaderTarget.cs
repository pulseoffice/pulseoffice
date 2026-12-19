using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioHeaderTarget
{
    BlockContainer Shown(FolioEditor editor, PageStyle style, HeaderFooterContent region);

    BlockContainer OnPage(FolioEditor editor, PageStyle style, HeaderFooterContent region, int index);

    int CaretPage(FolioEditor editor);

    HeaderVariant VariantOn(FolioEditor editor, PageStyle style, int index);
}

public enum HeaderVariant
{
    Default,
    First,
    Even,
}

public sealed class FolioHeaderTarget(IFolioPageJump pages, IBlockTree tree) : IFolioHeaderTarget
{
    public BlockContainer Shown(FolioEditor editor, PageStyle style, HeaderFooterContent region)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(region);
        var variants = new[] { region.First, region.Even, region.Default }.OfType<BlockContainer>().ToList();
        if (variants.FirstOrDefault(container => Holds(container, editor.Caret.ParagraphId)) is { } holding) return holding;
        var layout = editor.Layout.Pages;
        if (layout.Count == 0) return region.Default;
        return OnPage(editor, style, region, CaretPage(editor));
    }

    public int CaretPage(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var count = editor.Layout.Pages.Count;
        return count == 0 ? 0 : Math.Clamp(pages.PageOf(editor, editor.Caret), 1, count) - 1;
    }

    public HeaderVariant VariantOn(FolioEditor editor, PageStyle style, int index)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(style);
        var layout = editor.Layout.Pages;
        if (index < 0 || index >= layout.Count) return HeaderVariant.Default;
        if (style.FirstPageDifferent && (index == 0 || layout[index - 1].StyleName != layout[index].StyleName)) return HeaderVariant.First;
        return style.EvenPagesDifferent && (index + 1) % 2 == 0 ? HeaderVariant.Even : HeaderVariant.Default;
    }

    public BlockContainer OnPage(FolioEditor editor, PageStyle style, HeaderFooterContent region, int index)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(region);
        var layout = editor.Layout.Pages;
        if (index < 0 || index >= layout.Count) return region.Default;
        var variants = new[] { region.First, region.Even, region.Default }.OfType<BlockContainer>().ToList();
        var page = layout[index];
        var shown = new[] { page.Header, page.Footer }.OfType<PulseOffice.Documents.Layout.Tree.AreaBox>()
            .SelectMany(area => area.Lines).Select(line => line.ParagraphId).ToHashSet(StringComparer.Ordinal);
        if (variants.FirstOrDefault(container => tree.Paragraphs(container).Any(paragraph => shown.Contains(paragraph.Id))) is { } laid) return laid;
        return VariantOn(editor, style, index) switch
        {
            HeaderVariant.First => region.First ?? region.Default,
            HeaderVariant.Even => region.Even ?? region.Default,
            _ => region.Default,
        };
    }

    private bool Holds(BlockContainer container, string paragraphId) =>
        tree.Paragraphs(container).Any(paragraph => paragraph.Id == paragraphId);
}
