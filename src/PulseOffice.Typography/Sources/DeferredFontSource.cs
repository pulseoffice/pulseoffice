using PulseOffice.Document.Fonts;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Typography.Catalog;

namespace PulseOffice.Typography.Sources;

public sealed class DeferredFontSource(string id, FontOrigin origin, Func<IFontSource> create) : IFontSource
{
    private readonly Lazy<IFontSource> _inner = new(create ?? throw new ArgumentNullException(nameof(create)));

    public string Id { get; } = id ?? throw new ArgumentNullException(nameof(id));

    public FontOrigin Origin { get; } = origin;

    public Task<IReadOnlyList<FontFamilyInfo>> ListAsync(CancellationToken ct = default) => _inner.Value.ListAsync(ct);

    public Task<OperationResult<IReadOnlyList<EmbeddedFontFile>>> FetchAsync(
        FontFamilyInfo family, IProgress<FontProgress>? progress = null, CancellationToken ct = default) =>
        _inner.Value.FetchAsync(family, progress, ct);
}
