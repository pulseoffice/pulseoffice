using PulseOffice.Document.Fonts;
using PulseOffice.Typography.Catalog;
using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Typography.Sources;

public interface IFontSource
{
    string Id { get; }

    FontOrigin Origin { get; }

    bool IsVolatile => false;

    Task<IReadOnlyList<FontFamilyInfo>> ListAsync(CancellationToken ct = default);

    Task<IReadOnlyList<FontFamilyInfo>> ListLocalAsync(CancellationToken ct = default) =>
        Origin == FontOrigin.Online ? Task.FromResult<IReadOnlyList<FontFamilyInfo>>([]) : ListAsync(ct);

    bool HasDownloads => Origin == FontOrigin.Downloaded;

    Task<OperationResult<IReadOnlyList<EmbeddedFontFile>>> FetchLocalAsync(FontFamilyInfo family, CancellationToken ct = default) =>
        Origin == FontOrigin.Online
            ? Task.FromResult(OperationResult<IReadOnlyList<EmbeddedFontFile>>.Fail(Diagnostic.Error("FONT052", $"'{family.Family}' is not available on this computer.").With(family.Family)))
            : FetchAsync(family, null, ct);

    Task<OperationResult<IReadOnlyList<EmbeddedFontFile>>> FetchAsync(
        FontFamilyInfo family, IProgress<FontProgress>? progress = null, CancellationToken ct = default);
}

public interface IInstalledFontNames
{
    IReadOnlyList<string> Families { get; }
}
