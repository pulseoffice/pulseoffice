using PulseOffice.Data.Sqlite;
using Xunit;

namespace PulseOffice.Data.Tests;

public sealed class ConnectionTestFailureTests
{
    [Fact]
    public async Task A_failed_connection_test_carries_the_driver_message()
    {
        var missing = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulse-missing-" + Guid.NewGuid().ToString("N"), "none.db");
        var descriptor = new ConnectionDescriptor
        {
            Id = "c",
            DisplayName = "c",
            Provider = DatabaseProviderKind.Sqlite,
            ConnectionString = $"Data Source={missing};Mode=ReadOnly",
        };

        var test = await new SqliteDatabaseProvider(new NoCredentialStore()).TestConnectionAsync(descriptor, TestContext.Current.CancellationToken);

        Assert.False(test.Reachable);
        Assert.False(string.IsNullOrWhiteSpace(test.Failure));
    }
}
