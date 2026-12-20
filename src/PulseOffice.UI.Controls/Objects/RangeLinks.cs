using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.UI.Controls.Objects;

public interface IRangeLinks
{
    IReadOnlyList<ExternalLink> Describe(IEnumerable<(string Id, SheetRangeLink Link)> links);

    Task<CellRangeContent?> ReadAsync(SheetRangeLink link, CancellationToken ct);

    Task<SheetRangeLink?> ChangeSourceAsync(SheetRangeLink link, CancellationToken ct);
}

public sealed class RangeLinks(ISheetRangeLinkReader reader, IFileDialogService dialogs, ITextCatalog texts) : IRangeLinks
{
    public IReadOnlyList<ExternalLink> Describe(IEnumerable<(string Id, SheetRangeLink Link)> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        return [.. links.Select(entry => new ExternalLink(entry.Id, Name(entry.Link), entry.Link.Source, File.Exists(entry.Link.Source)))];
    }

    public Task<CellRangeContent?> ReadAsync(SheetRangeLink link, CancellationToken ct) => reader.ReadAsync(link, ct);

    public async Task<SheetRangeLink?> ChangeSourceAsync(SheetRangeLink link, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(link);
        var filters = new[] { new FileFilter(texts["links.range.sources"], reader.Extensions) };
        var chosen = await dialogs.OpenFileAsync(texts["links.range.changeSource"], filters, ct).ConfigureAwait(true);
        if (chosen is null) return null;
        await using (chosen.ConfigureAwait(true)) return link with { Source = chosen.Path };
    }

    private static string Name(SheetRangeLink link) => $"{link.Sheet}!{link.Range}";
}
