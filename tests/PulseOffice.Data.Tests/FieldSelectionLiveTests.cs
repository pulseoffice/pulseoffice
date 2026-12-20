using PulseOffice.Data;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class FieldSelectionLiveTests
{
    private sealed class OneConnection(ConnectionDescriptor connection) : IConnectionDirectory
    {
        public IReadOnlyList<ConnectionDescriptor> All => [connection];

        public ConnectionDescriptor? Find(string id) => id == connection.Id ? connection : null;

        public Task<bool> SaveAsync(ConnectionDescriptor descriptor, string? secret, CancellationToken ct = default) => Task.FromResult(true);

        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    public static TheoryData<string> Servers()
    {
        var data = new TheoryData<string>();
        foreach (var server in LiveServers.All) data.Add(server.Name);
        return data;
    }

    [Theory]
    [MemberData(nameof(Servers))]
    public async Task Duplicate_and_spaced_names_of_an_ordered_query_keep_the_chosen_columns_and_order(string name)
    {
        var (provider, descriptor) = Require(name);
        var sql = $"SELECT n AS a, n * 10 AS a, n * 100 AS {provider.QuoteIdentifier("odd name")} "
            + "FROM (SELECT 3 AS n UNION ALL SELECT 1 UNION ALL SELECT 2) s ORDER BY n;";

        var rows = await Chosen(provider, descriptor, sql, [1, 2], ["a", "odd name"]);

        if (rows is null) return;
        Assert.Equal([[10L, 100L], [20L, 200L], [30L, 300L]], rows);
    }

    [Theory]
    [MemberData(nameof(Servers))]
    public async Task Distinct_names_of_an_ordered_query_can_be_chosen_on_every_server_version(string name)
    {
        var (provider, descriptor) = Require(name);
        Assert.Equal(name == LiveServers.MySql57.Name, await NamesOnly(provider, descriptor));
        const string sql = "SELECT n AS a, n * 10 AS b, n * 100 AS c FROM (SELECT 3 AS n UNION ALL SELECT 1 UNION ALL SELECT 2) s ORDER BY n DESC";

        var rows = await Chosen(provider, descriptor, sql, [0, 2], ["a", "c"]);

        Assert.Equal([[3L, 300L], [2L, 200L], [1L, 100L]], rows);
    }

    [Theory]
    [MemberData(nameof(Servers))]
    public async Task A_query_with_its_own_common_table_expression_is_extended_not_nested(string name)
    {
        var (provider, descriptor) = Require(name);
        Assert.SkipWhen(name == LiveServers.MySql57.Name, $"{name} has no common table expressions.");
        Assert.False(await NamesOnly(provider, descriptor));
        const string sql = "WITH src (n) AS (SELECT 2 UNION ALL SELECT 1 UNION ALL SELECT 3) "
            + "SELECT n, n + 1 AS n, n + 2 AS m FROM src ORDER BY src.n DESC";

        var rows = await Chosen(provider, descriptor, sql, [0, 2], ["n", "m"]);

        Assert.NotNull(rows);
        Assert.Equal([[3L, 5L], [2L, 4L], [1L, 3L]], rows);
    }

    private static async Task<bool> NamesOnly(IDatabaseProvider provider, ConnectionDescriptor descriptor)
    {
        var probe = await provider.ExecuteAsync(descriptor, new QueryDefinition { Sql = "SELECT 1 AS a" }, TestContext.Current.CancellationToken);
        return provider.FieldSelectionFor(probe.ServerVersion).Style == FieldSelectionStyle.NamesOnly;
    }

    private static async Task<List<long[]>?> Chosen(
        IDatabaseProvider provider, ConnectionDescriptor descriptor, string sql, int[] kept, string[] names)
    {
        var ct = TestContext.Current.CancellationToken;
        var registry = new DatabaseProviderRegistry();
        registry.Register(provider);
        var selection = new QueryFieldSelection(new OneConnection(descriptor), registry, new SqlTopLevelScanner());
        var fetched = await provider.ExecuteAsync(descriptor, new QueryDefinition { Sql = sql }, ct);
        var chosen = selection.Choose(descriptor.Id, sql, fetched, kept);
        var namesOnly = provider.FieldSelectionFor(fetched.ServerVersion).Style == FieldSelectionStyle.NamesOnly;
        if (chosen is null && namesOnly && fetched.Columns.Select(column => column.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() < fetched.Columns.Count)
            return null;
        Assert.NotNull(chosen);

        var rerun = await provider.ExecuteAsync(descriptor, new QueryDefinition { Sql = chosen.Sql }, ct);

        Assert.Equal(names, rerun.Columns.Select(column => column.Name));
        Assert.Equal(chosen.Result.Rows.Select(Longs), rerun.Rows.Select(Longs));
        return [.. rerun.Rows.Select(Longs)];
    }

    private static long[] Longs(object?[] row) => [.. row.Select(value => Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture))];

    private static (IDatabaseProvider Provider, ConnectionDescriptor Descriptor) Require(string name)
    {
        var server = LiveServers.All.Single(candidate => candidate.Name == name);
        Assert.SkipUnless(LiveServers.IsReachable(server), $"{server.Name} is not listening on port {server.Port}.");
        return (LiveServers.Provider(server), LiveServers.Descriptor(server));
    }
}
