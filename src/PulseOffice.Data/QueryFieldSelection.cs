namespace PulseOffice.Data;

public sealed record QueryFields(string Sql, QueryResult Result);

public enum FieldSelectionStyle
{
    NamesOnly,
    Positional,
}

public sealed record FieldSelectionDialect(FieldSelectionStyle Style, string? OrderKeepingSuffix, string? OrderKeepingTop = null)
{
    public static FieldSelectionDialect NamesOnly { get; } = new(FieldSelectionStyle.NamesOnly, null);
}

public interface IQueryFieldSelection
{
    bool CanChoose(string connectionId, QueryResult result);

    QueryFields? Choose(string connectionId, string sql, QueryResult fetched, IReadOnlyList<int> kept);
}

public sealed class QueryFieldSelection(IConnectionDirectory connections, DatabaseProviderRegistry providers, ISqlTopLevelScanner scanner) : IQueryFieldSelection
{
    public const string Alias = "pulse_fields";

    public bool CanChoose(string connectionId, QueryResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Columns.Count < 2 || Provider(connectionId) is not { } provider) return false;
        return provider.FieldSelectionFor(result.ServerVersion).Style == FieldSelectionStyle.Positional || HasDistinctNames(result);
    }

    public QueryFields? Choose(string connectionId, string sql, QueryResult fetched, IReadOnlyList<int> kept)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(fetched);
        ArgumentNullException.ThrowIfNull(kept);
        var chosen = kept.Where(index => index >= 0 && index < fetched.Columns.Count).Distinct().Order().ToList();
        if (chosen.Count == 0) return null;
        if (chosen.Count == fetched.Columns.Count) return new QueryFields(sql, fetched);
        if (!CanChoose(connectionId, fetched) || Provider(connectionId) is not { } provider) return null;
        var body = sql.TrimEnd();
        while (body.EndsWith(';')) body = body[..^1].TrimEnd();
        var dialect = provider.FieldSelectionFor(fetched.ServerVersion);
        if (dialect.OrderKeepingSuffix is not null || dialect.OrderKeepingTop is not null) body = KeepingOrder(body, dialect);
        var rewritten = dialect.Style == FieldSelectionStyle.Positional
            ? Positional(provider, body, fetched, chosen)
            : ByName(provider, body, fetched, chosen);
        var result = fetched with
        {
            Columns = [.. chosen.Select(index => fetched.Columns[index] with { Name = OutputName(fetched, index) })],
            Rows = [.. fetched.Rows.Select(row => chosen.Select(index => index < row.Length ? row[index] : null).ToArray())],
        };
        return new QueryFields(rewritten, result);
    }

    private IDatabaseProvider? Provider(string connectionId) =>
        connections.Find(connectionId) is { } connection && providers.IsAvailable(connection.Provider) ? providers.Get(connection.Provider) : null;

    private static bool HasDistinctNames(QueryResult result) =>
        result.Columns.All(column => !string.IsNullOrWhiteSpace(column.Name))
        && result.Columns.Select(column => column.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == result.Columns.Count;

    private static string OutputName(QueryResult fetched, int index) =>
        string.IsNullOrWhiteSpace(fetched.Columns[index].Name) ? $"column{index + 1}" : fetched.Columns[index].Name;

    private static string ByName(IDatabaseProvider provider, string body, QueryResult fetched, List<int> chosen)
    {
        var list = string.Join(", ", chosen.Select(index => provider.QuoteIdentifier(fetched.Columns[index].Name)));
        return $"SELECT {list} FROM (\n{body}\n) {Alias}";
    }

    private string Positional(IDatabaseProvider provider, string body, QueryResult fetched, List<int> chosen)
    {
        var names = string.Join(", ", Enumerable.Range(1, fetched.Columns.Count).Select(position => $"{Alias}_{position}"));
        var list = string.Join(", ", chosen.Select(index => $"{Alias}_{index + 1} AS {provider.QuoteIdentifier(OutputName(fetched, index))}"));
        var words = scanner.Words(body);
        var main = words.Count > 0 && words[0].Word == "WITH"
            ? words.Skip(1).FirstOrDefault(word => word.Word is "SELECT" or "VALUES" or "TABLE")
            : null;
        if (main is null) return $"WITH {Alias} ({names}) AS (\n{body}\n) SELECT {list} FROM {Alias}";
        var head = body[..main.Start].TrimEnd();
        return $"{head},\n{Alias} ({names}) AS (\n{body[main.Start..]}\n) SELECT {list} FROM {Alias}";
    }

    private string KeepingOrder(string body, FieldSelectionDialect dialect)
    {
        var words = scanner.Words(body);
        var order = words.Select((word, position) => (word, position))
            .LastOrDefault(pair => pair.word.Word == "ORDER" && pair.position + 1 < words.Count && words[pair.position + 1].Word == "BY");
        if (order.word is null) return body;
        var after = words.Skip(order.position + 2).Select(word => word.Word).ToList();
        if (after.Contains("OFFSET") || after.Contains("FOR") || after.Contains("LIMIT") || after.Contains("FETCH")) return body;
        var selects = words.Take(order.position).Select((word, position) => (word, position)).Where(pair => pair.word.Word == "SELECT").ToList();
        if (selects.Count > 0)
        {
            var last = selects[^1].position;
            var next = words.Skip(last + 1).Take(2).Select(word => word.Word).ToList();
            if (next.FirstOrDefault() == "TOP" || next.Count == 2 && next[0] is "DISTINCT" or "ALL" && next[1] == "TOP") return body;
            if (dialect.OrderKeepingTop is { } top)
            {
                var keyword = next.FirstOrDefault() is "DISTINCT" or "ALL" ? words[last + 1] : words[last];
                var at = keyword.Start + keyword.Word.Length;
                return body[..at] + " " + top + body[at..];
            }
        }
        return dialect.OrderKeepingSuffix is { } suffix ? body + " " + suffix : body;
    }
}
