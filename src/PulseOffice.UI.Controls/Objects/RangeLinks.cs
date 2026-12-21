using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Objects;

public interface IRangeLinks
{
    IReadOnlyList<ExternalLink> Describe(IEnumerable<LinkedRange> links);

    string Name(SheetRangeLink link);

    Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> ranges, CancellationToken ct);

    Task<SheetRangeLink?> ChangeSourceAsync(SheetRangeLink link, CancellationToken ct);
}

public sealed class RangeLinks(ISheetRangeLinkReader reader, IFileDialogService dialogs, ITextCatalog texts) : IRangeLinks
{
    public IReadOnlyList<ExternalLink> Describe(IEnumerable<LinkedRange> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        return [.. links.Select(entry => new ExternalLink(entry.Id, $"{Name(entry.Link)} · {texts[entry.Form == RangeLinkForm.Picture ? "exchange.paste.mode.linkedPicture" : "exchange.paste.mode.linkedTable"]}", entry.Link.Source, File.Exists(entry.Link.Source)) { Refresh = entry.Link.Refresh })];
    }

    public Task<IReadOnlyList<RangeLinkReading>> ReadAsync(IReadOnlyList<LinkedRange> ranges, CancellationToken ct) => reader.ReadAsync(ranges, ct);

    public async Task<SheetRangeLink?> ChangeSourceAsync(SheetRangeLink link, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        var filters = new[] { new FileFilter(texts["links.range.sources"], reader.Extensions) };
        var chosen = await dialogs.OpenFileAsync(texts["links.range.changeSource"], filters, ct).ConfigureAwait(true);
        if (chosen is null) return null;
        await using (chosen.ConfigureAwait(true)) return link with { Source = chosen.Path, Digest = null };
    }

    public string Name(SheetRangeLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return $"{link.Sheet}!{link.Range}";
    }
}
