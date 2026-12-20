using PulseOffice.Data;
using PulseOffice.Data.Sqlite;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class QueryFieldSelectionTests
{
    private sealed class OneConnection(ConnectionDescriptor connection) : IConnectionDirectory
    {
        public IReadOnlyList<ConnectionDescriptor> All => [connection];

        public ConnectionDescriptor? Find(string id) => id == connection.Id ? connection : null;

        public Task<bool> SaveAsync(ConnectionDescriptor descriptor, string? secret, CancellationToken ct = default) => Task.FromResult(true);

        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static readonly ConnectionDescriptor Memory = new()
    {
        Id = "memory",
        DisplayName = "Memory",
        Provider = DatabaseProviderKind.Sqlite,
        ConnectionString = "Data Source=:memory:",
    };

    private readonly SqliteDatabaseProvider _provider = new(new NoCredentialStore());

    private IQueryFieldSelection Selection()
    {
        var registry = new DatabaseProviderRegistry();
        registry.Register(_provider);
        return new QueryFieldSelection(new OneConnection(Memory), registry, new SqlTopLevelScanner());
    }

    private static QueryResult Result(params string[] names) =>
        new([.. names.Select(name => new ResultColumn(name, typeof(int), true))], [new object?[] { 1, 2, 3 }], TimeSpan.Zero, false);

    [Fact]
    public async Task The_rewritten_query_returns_only_the_kept_columns_and_the_preview_is_filtered_in_memory()
    {
        const string sql = "SELECT 1 AS a, 2 AS \"b c\", 3 AS d;";
        var chosen = Selection().Choose("memory", sql, Result("a", "b c", "d"), [2, 1])!;

        Assert.Equal(["b c", "d"], chosen.Result.Columns.Select(column => column.Name));
        Assert.Equal([2, 3], chosen.Result.Rows[0].Cast<int>());
        var run = await _provider.ExecuteAsync(Memory, new QueryDefinition { Sql = chosen.Sql }, TestContext.Current.CancellationToken);
        Assert.Equal(["b c", "d"], run.Columns.Select(column => column.Name));
    }

    [Fact]
    public void Keeping_every_column_keeps_the_query_and_nothing_kept_chooses_nothing()
    {
        var selection = Selection();
        var all = Result("a", "b", "c");

        Assert.Same(all, selection.Choose("memory", "SELECT 1", all, [0, 1, 2])!.Result);
        Assert.Null(selection.Choose("memory", "SELECT 1", all, []));
        Assert.False(selection.CanChoose("missing", all));
    }

    [Fact]
    public async Task Duplicate_and_unnamed_columns_are_chosen_by_position()
    {
        const string sql = "SELECT 1 AS a, 2 AS A, 3";
        var fetched = Result("a", "A", "");
        Assert.True(Selection().CanChoose("memory", fetched));

        var chosen = Selection().Choose("memory", sql, fetched, [1, 2])!;

        Assert.Equal(["A", "column3"], chosen.Result.Columns.Select(column => column.Name));
        var run = await _provider.ExecuteAsync(Memory, new QueryDefinition { Sql = chosen.Sql }, TestContext.Current.CancellationToken);
        Assert.Equal([2L, 3L], run.Rows[0].Select(Convert.ToInt64));
    }

    [Fact]
    public async Task A_query_with_its_own_common_table_expressions_keeps_them()
    {
        const string sql = "WITH t (x, y) AS (SELECT 1, 2) SELECT x, y, x + y AS z FROM t ORDER BY x";
        var chosen = Selection().Choose("memory", sql, Result("x", "y", "z"), [2])!;

        var run = await _provider.ExecuteAsync(Memory, new QueryDefinition { Sql = chosen.Sql }, TestContext.Current.CancellationToken);
        Assert.Equal(["z"], run.Columns.Select(column => column.Name));
        Assert.Equal(3L, Convert.ToInt64(run.Rows[0][0]));
    }
}
