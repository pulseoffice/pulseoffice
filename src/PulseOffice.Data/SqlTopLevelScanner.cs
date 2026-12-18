namespace PulseOffice.Data;

public sealed record SqlTopLevelWord(string Word, int Start);

public interface ISqlTopLevelScanner
{
    IReadOnlyList<SqlTopLevelWord> Words(string sql);
}

public sealed class SqlTopLevelScanner : ISqlTopLevelScanner
{
    public IReadOnlyList<SqlTopLevelWord> Words(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var words = new List<SqlTopLevelWord>();
        var depth = 0;
        var index = 0;
        while (index < sql.Length)
        {
            var c = sql[index];
            if (c is '\'' or '"' or '`') index = SkipQuoted(sql, index, c);
            else if (c == '[') index = SkipQuoted(sql, index, ']');
            else if (c == '-' && At(sql, index + 1) == '-') index = SkipLine(sql, index);
            else if (c == '/' && At(sql, index + 1) == '*') index = SkipBlock(sql, index);
            else if (c == '(') { depth++; index++; }
            else if (c == ')') { depth = Math.Max(0, depth - 1); index++; }
            else if (char.IsLetter(c) || c == '_')
            {
                var start = index;
                while (index < sql.Length && (char.IsLetterOrDigit(sql[index]) || sql[index] is '_' or '$')) index++;
                if (depth == 0) words.Add(new SqlTopLevelWord(sql[start..index].ToUpperInvariant(), start));
            }
            else index++;
        }
        return words;
    }

    private static char At(string sql, int index) => index < sql.Length ? sql[index] : '\0';

    private static int SkipQuoted(string sql, int index, char close)
    {
        var i = index + 1;
        while (i < sql.Length)
        {
            if (sql[i] == close)
            {
                if (At(sql, i + 1) == close) { i += 2; continue; }
                return i + 1;
            }
            i++;
        }
        return sql.Length;
    }

    private static int SkipLine(string sql, int index)
    {
        var end = sql.IndexOf('\n', index);
        return end < 0 ? sql.Length : end + 1;
    }

    private static int SkipBlock(string sql, int index)
    {
        var end = sql.IndexOf("*/", index + 2, StringComparison.Ordinal);
        return end < 0 ? sql.Length : end + 2;
    }
}
