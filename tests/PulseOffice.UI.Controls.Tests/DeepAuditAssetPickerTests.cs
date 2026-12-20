using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class DeepAuditAssetPickerTests
{
    private sealed class SlowLibrary : IAssetLibrary
    {
        public Dictionary<string, TaskCompletionSource<IReadOnlyList<VectorAsset>>> Pending { get; } = [];

        public IReadOnlyCollection<AssetPack> Packs { get; init; } = [];

        public Task<IReadOnlyList<VectorAsset>> SearchAsync(string query, AssetPackKind? kind = null, string? packId = null, CancellationToken ct = default)
        {
            var completion = new TaskCompletionSource<IReadOnlyList<VectorAsset>>();
            Pending[query] = completion;
            return completion.Task;
        }

        public Task<VectorAsset?> GetAsync(string packId, string itemId, CancellationToken ct = default) => Task.FromResult<VectorAsset?>(null);

        public Task<VectorAsset> ResolveGlyphAsync(GlyphOrigin origin, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private static VectorAsset Asset(string id) => new() { Id = id, Name = id, SourceKind = VectorSourceKind.InlineSvg };

    [Fact]
    public Task LaRicercaNonBloccaIlThreadENonSovrascriveConRisultatiVecchi() => MacroEventsViewTests.Session.Dispatch(async () =>
    {
        var library = new SlowLibrary();
        var view = new AssetPickerView(library, new TextCatalog(UiLanguage.Italian));

        var older = view.ShowAsync("vecchia");
        var newer = view.ShowAsync("nuova");
        library.Pending["nuova"].SetResult([Asset("a")]);
        await newer;
        library.Pending["vecchia"].SetResult([Asset("b"), Asset("c")]);
        await older;
        library.Pending[string.Empty].SetResult([]);
        await view.Searched;

        Assert.Equal(1, view.ShownCount);
    }, CancellationToken.None);

    private static AssetPack Pack(string id, string version) => new()
    {
        Id = id, DisplayName = "Icons", Version = version, Kind = AssetPackKind.Icons,
        License = AssetLicense.Mit,
    };

    [Fact]
    public Task Collections_with_the_same_name_are_told_apart() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var library = new SlowLibrary { Packs = [Pack("a", "1"), Pack("b", "2")] };
        var view = new AssetPickerView(library, new TextCatalog(UiLanguage.English));

        Assert.Equal(3, view.PackLabels.Distinct().Count());
        return Task.CompletedTask;
    }, CancellationToken.None);
}
