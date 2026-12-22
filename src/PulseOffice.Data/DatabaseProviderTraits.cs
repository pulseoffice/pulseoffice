namespace PulseOffice.Data;

public interface IDatabaseProviderTraits
{
    bool UsesCredentials(DatabaseProviderKind kind);

    IReadOnlyList<string> FileExtensions(DatabaseProviderKind kind);

    string FileConnectionString(DatabaseProviderKind kind, string path);
}

public sealed class DatabaseProviderTraits : IDatabaseProviderTraits
{
    public bool UsesCredentials(DatabaseProviderKind kind) => kind != DatabaseProviderKind.Sqlite;

    public IReadOnlyList<string> FileExtensions(DatabaseProviderKind kind) =>
        kind == DatabaseProviderKind.Sqlite ? ["db", "sqlite", "sqlite3", "db3"] : [];

    public string FileConnectionString(DatabaseProviderKind kind, string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return kind == DatabaseProviderKind.Sqlite
            ? new System.Data.Common.DbConnectionStringBuilder { ["Data Source"] = path }.ConnectionString
            : throw new ArgumentOutOfRangeException(nameof(kind));
    }
}
