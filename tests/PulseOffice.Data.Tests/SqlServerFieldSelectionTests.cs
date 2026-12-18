using PulseOffice.Data;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class SqlServerFieldSelectionTests
{
    private sealed class OneConnection(ConnectionDescriptor connection) : IConnectionDirectory
    {
        public IReadOnlyList<ConnectionDescriptor> All => [connection];

        public ConnectionDescriptor? Find(string id) => id == connection.Id ? connection : null;

        public Task SaveAsync(ConnectionDescriptor descriptor, string? secret, CancellationToken ct = default) => Task.CompletedTask;

        public Task RemoveAsync(string id, CancellationToken ct = default) => Task.CompletedTask;
    }

    private static readonly ConnectionDescriptor Server = new()
    {
        Id = "server",
        DisplayName = "Server",
        Provider = DatabaseProviderKind.SqlServer,
        ConnectionString = "Server=localhost",
    };

    private static IQueryFieldSelection Selection()
    {
        var registry = new DatabaseProviderRegistry();
        registry.Register(new PulseOffice.Data.SqlServer.SqlServerDatabaseProvider(new NoCredentialStore()));
        return new QueryFieldSelection(new OneConnection(Server), registry, new SqlTopLevelScanner());
    }

    private static QueryResult Result(params string[] names) =>
        new([.. names.Select(name => new ResultColumn(name, typeof(int), true))], [], TimeSpan.Zero, false);

    [Fact]
    public void An_outer_ordering_gets_an_offset_so_it_is_allowed_inside_the_wrapper()
    {
        var sql = Selection().Choose("server", "SELECT a, b FROM t ORDER BY a;", Result("a", "b"), [1])!.Sql;

        Assert.Contains("ORDER BY a OFFSET 0 ROWS\n)", sql, StringComparison.Ordinal);
        Assert.StartsWith("WITH pulse_fields (pulse_fields_1, pulse_fields_2)", sql, StringComparison.Ordinal);
        Assert.EndsWith("SELECT pulse_fields_2 AS [b] FROM pulse_fields", sql, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SELECT TOP 5 a, b FROM t ORDER BY a")]
    [InlineData("SELECT a, b FROM t ORDER BY a OFFSET 2 ROWS")]
    [InlineData("SELECT a, b FROM (SELECT TOP 3 a, b FROM t ORDER BY a) s")]
    [InlineData("SELECT a, 'ORDER BY' AS b FROM t")]
    public void Orderings_already_allowed_or_nested_are_left_alone(string query)
    {
        var sql = Selection().Choose("server", query, Result("a", "b"), [0])!.Sql;

        Assert.DoesNotContain("OFFSET 0 ROWS", sql, StringComparison.Ordinal);
    }
}
