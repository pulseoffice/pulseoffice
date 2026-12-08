using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioHeaderTarget
{
    BlockContainer Shown(FolioEditor editor, PageStyle style, HeaderFooterContent region);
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
        var index = Math.Clamp(pages.PageOf(editor, editor.Caret), 1, layout.Count) - 1;
        var page = layout[index];
        var shown = new[] { page.Header, page.Footer }.OfType<PulseOffice.Documents.Layout.Tree.AreaBox>()
            .SelectMany(area => area.Lines).Select(line => line.ParagraphId).ToHashSet(StringComparer.Ordinal);
        if (variants.FirstOrDefault(container => tree.Paragraphs(container).Any(paragraph => shown.Contains(paragraph.Id))) is { } laid) return laid;
        var first = style.FirstPageDifferent && (index == 0 || layout[index - 1].StyleName != page.StyleName);
        if (first) return region.First ?? region.Default;
        var even = style.EvenPagesDifferent && (index + 1) % 2 == 0;
        return even ? region.Even ?? region.Default : region.Default;
    }

    private bool Holds(BlockContainer container, string paragraphId) =>
        tree.Paragraphs(container).Any(paragraph => paragraph.Id == paragraphId);
}
