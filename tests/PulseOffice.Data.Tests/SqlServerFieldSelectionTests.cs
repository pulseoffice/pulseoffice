using PulseOffice.Data;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class SqlServerFieldSelectionTests
{
    private sealed class OneConnection(ConnectionDescriptor connection) : IConnectionDirectory
    {
        public IReadOnlyList<ConnectionDescriptor> All => [connection];

        public ConnectionDescriptor? Find(string id) => id == connection.Id ? connection : null;

        public Task<bool> SaveAsync(ConnectionDescriptor descriptor, string? secret, CancellationToken ct = default) => Task.FromResult(true);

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
    [InlineData("SELECT a, b FROM t ORDER BY a", "SELECT TOP (2147483647) a, b FROM t ORDER BY a\n)")]
    [InlineData("SELECT DISTINCT a, b FROM t ORDER BY a", "SELECT DISTINCT TOP (2147483647) a, b FROM t ORDER BY a\n)")]
    public void Servers_before_2012_keep_an_outer_ordering_with_top(string query, string expected)
    {
        var fetched = Result("a", "b") with { ServerVersion = "10.50.6000" };

        var sql = Selection().Choose("server", query, fetched, [1])!.Sql;

        Assert.Contains(expected, sql, StringComparison.Ordinal);
        Assert.DoesNotContain("OFFSET", sql, StringComparison.Ordinal);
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

public sealed class MySqlFieldSelectionDialectTests
{
    [Theory]
    [InlineData("8.0.46", true)]
    [InlineData("8.4.3", true)]
    [InlineData("5.7.44", false)]
    [InlineData("5.7.44-log", false)]
    [InlineData("11.4.2-MariaDB-ubu2404", true)]
    [InlineData("10.2.44-MariaDB", true)]
    [InlineData("10.1.48-MariaDB", false)]
    [InlineData(null, true)]
    public void Common_table_expressions_are_used_only_from_the_versions_that_have_them(string? version, bool positional)
    {
        var provider = new PulseOffice.Data.MySql.MySqlDatabaseProvider(new NoCredentialStore());

        Assert.Equal(positional, provider.FieldSelectionFor(version).Style == FieldSelectionStyle.Positional);
    }

    [Theory]
    [InlineData("11.4.2-MariaDB-ubu2404", true)]
    [InlineData("8.0.46", false)]
    public void MariaDb_ordered_subqueries_get_a_limit_so_their_order_is_kept(string version, bool limited)
    {
        var provider = new PulseOffice.Data.MySql.MySqlDatabaseProvider(new NoCredentialStore());

        Assert.Equal(limited, provider.FieldSelectionFor(version).OrderKeepingSuffix is not null);
    }
}
