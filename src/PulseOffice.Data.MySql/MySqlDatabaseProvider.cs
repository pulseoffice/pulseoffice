using System.Data;
using System.Data.Common;
using MySqlConnector;
using PulseOffice.Data;

namespace PulseOffice.Data.MySql;

public sealed class MySqlDatabaseProvider(ICredentialStore credentials) : AdoDatabaseProvider(credentials)
{
    public override DatabaseProviderKind Kind => DatabaseProviderKind.MySql;
    public override string DisplayName => "MySQL / MariaDB";

    protected override DbConnection CreateConnection(string connectionString) => new MySqlConnection(connectionString);

    protected override string ApplyCredentials(string connectionString, string? userName, string? secret)
    {
        var b = new MySqlConnectionStringBuilder(connectionString);
        if (userName is not null) b.UserID = userName;
        if (secret is not null) b.Password = secret;
        return b.ConnectionString;
    }

    protected override async Task<DbTransaction> BeginReadOnlyAsync(DbConnection connection, CancellationToken ct) =>
        await ((MySqlConnection)connection).BeginTransactionAsync(IsolationLevel.RepeatableRead, isReadOnly: true, ct);

    protected override string ListTablesSql => "SELECT CONCAT(table_schema,'.',table_name) FROM information_schema.tables WHERE table_schema NOT IN ('mysql','performance_schema','information_schema','sys') ORDER BY 1";

    private const string MariaDbOrderKeepingLimit = "LIMIT 18446744073709551615";

    public override FieldSelectionDialect FieldSelectionFor(string? serverVersion)
    {
        var mariaDb = serverVersion?.Contains("MariaDB", StringComparison.OrdinalIgnoreCase) == true;
        var style = SupportsCommonTableExpressions(serverVersion, mariaDb) ? FieldSelectionStyle.Positional : FieldSelectionStyle.NamesOnly;
        return new FieldSelectionDialect(style, mariaDb ? MariaDbOrderKeepingLimit : null);
    }

    private static bool SupportsCommonTableExpressions(string? serverVersion, bool mariaDb)
    {
        if (string.IsNullOrWhiteSpace(serverVersion)) return true;
        var digits = new string([.. serverVersion.TakeWhile(c => char.IsDigit(c) || c == '.')]);
        if (!Version.TryParse(digits.Contains('.', StringComparison.Ordinal) ? digits : digits + ".0", out var version)) return true;
        return version >= (mariaDb ? new Version(10, 2) : new Version(8, 0));
    }

    public override string QuoteIdentifier(string identifier) =>
        "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`";
}
