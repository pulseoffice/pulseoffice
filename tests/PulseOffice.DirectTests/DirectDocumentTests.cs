using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;
using Xunit;

namespace PulseOffice.DirectTests;

public abstract class DirectDocumentTests(string group)
{
    private const string Missing = "(documents missing)";

    private static readonly Lazy<DirectTestComposition> composition = new(() => new DirectTestComposition());

    protected static IEnumerable<ITheoryDataRow> Documents(string group)
    {
        IReadOnlyList<DocumentManifest> manifests;
        try
        {
            manifests = composition.Value.Catalog.Select(group);
        }
        catch (DirectoryNotFoundException)
        {
            return [new TheoryDataRow<string>(Missing)];
        }
        if (manifests.Count == 0)
            return [new TheoryDataRow<string>("(none selected)") { Skip = $"no {group} documents in the selection" }];
        return manifests.Select(manifest => new TheoryDataRow<string>(manifest.Id)
        {
            TestDisplayName = manifest.Id,
            Traits = new Dictionary<string, HashSet<string>>
            {
                ["Category"] = [manifest.Category],
                ["Format"] = [manifest.Format],
            },
        });
    }

    protected async Task VerifyAsync(string id)
    {
        Assert.False(id == Missing,
            $"{composition.Value.Settings.DocumentsRoot} does not exist: run './pulse-cmd.py direct generate' (tools/direct-tests/generate.py) first.");
        var manifest = composition.Value.Catalog.Select(group).Single(candidate => candidate.Id == id);
        var result = await composition.Value.Battery.RunAsync(manifest, TestContext.Current.CancellationToken);
        var pulse = result.Apps.SingleOrDefault(app => app.App == "pulseoffice");
        if (pulse is null) return;
        var failures = pulse.Checks.Where(check => check.Status == CheckStatus.Fail)
            .Select(check => $"{check.Name}: expected {check.Expected}, got {check.Actual}").ToList();
        Assert.True(pulse.Passed, $"PulseOffice failed on {id}:\n" + string.Join("\n", failures));
    }
}

[Trait("Group", "folio")]
public sealed class FolioDirectTests() : DirectDocumentTests("folio")
{
    public static IEnumerable<ITheoryDataRow> Selection => Documents("folio");

    [Theory]
    [MemberData(nameof(Selection), DisableDiscoveryEnumeration = true)]
    public Task Opens_and_matches_its_manifest(string document) => VerifyAsync(document);
}

[Trait("Group", "ledger")]
public sealed class LedgerDirectTests() : DirectDocumentTests("ledger")
{
    public static IEnumerable<ITheoryDataRow> Selection => Documents("ledger");

    [Theory]
    [MemberData(nameof(Selection), DisableDiscoveryEnumeration = true)]
    public Task Opens_and_matches_its_manifest(string document) => VerifyAsync(document);
}

[Trait("Group", "deck")]
public sealed class DeckDirectTests() : DirectDocumentTests("deck")
{
    public static IEnumerable<ITheoryDataRow> Selection => Documents("deck");

    [Theory]
    [MemberData(nameof(Selection), DisableDiscoveryEnumeration = true)]
    public Task Opens_and_matches_its_manifest(string document) => VerifyAsync(document);
}

[Trait("Group", "cross")]
public sealed class CrossDirectTests() : DirectDocumentTests("cross")
{
    public static IEnumerable<ITheoryDataRow> Selection => Documents("cross");

    [Theory]
    [MemberData(nameof(Selection), DisableDiscoveryEnumeration = true)]
    public Task Opens_and_matches_its_manifest(string document) => VerifyAsync(document);
}

