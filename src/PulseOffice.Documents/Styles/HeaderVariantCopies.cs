using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;

namespace PulseOffice.Documents.Styles;

public interface IHeaderVariantCopies
{
    void Separate(TextDocument document, PageStyle style);
}

public sealed class HeaderVariantCopies(IFragmentRemapper remapper) : IHeaderVariantCopies
{
    public void Separate(TextDocument document, PageStyle style)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(style);
        foreach (var region in new[] { style.Header, style.Footer })
        {
            if (style.FirstPageDifferent && region.First is null) region.First = Copy(document, region.Default);
            if (style.EvenPagesDifferent && region.Even is null) region.Even = Copy(document, region.Default);
        }
    }

    private BlockContainer Copy(TextDocument document, BlockContainer source) =>
        remapper.Remap(document, new DocumentFragment(source.Clone(), new StyleSheet(), [], [], [])).Blocks;
}
