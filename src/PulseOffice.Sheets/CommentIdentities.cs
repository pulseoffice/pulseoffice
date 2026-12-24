using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public sealed record CommentPerson(string Id, string Name, string UserId, string ProviderId)
{
    public const string LocalProvider = "None";

    public const string UnknownName = "?";

    public string? AuthorName => UserId.Length == 0 && Name == UnknownName ? null : Name;
}

public sealed record CommentThreadIdentity(string Id, IReadOnlyList<string> Replies);

public interface ICommentIdentities
{
    IReadOnlyList<CommentPerson> People { get; }

    CommentPerson PersonOf(string? name, CommentPerson? account);

    CommentThreadIdentity ThreadOf(Worksheet sheet, CellAddress address);

    string MentionId(string commentId, int index);
}

public sealed class CommentIdentities : ICommentIdentities
{
    private readonly Dictionary<(Worksheet Sheet, CellAddress Address), CommentThreadIdentity> _threads = [];
    private readonly HashSet<string> _used = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CommentPerson, CommentPerson> _accounts = [];
    private readonly Dictionary<string, CommentPerson> _byName = new(StringComparer.Ordinal);
    private readonly HashSet<string> _personIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CommentPerson> _people = [];

    public CommentIdentities(Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        var threads = workbook.Sheets
            .SelectMany((sheet, index) => sheet.Comments.Where(pair => pair.Value.IsThread).OrderBy(pair => pair.Key)
                .Select(pair => (Sheet: sheet, Index: index, Address: pair.Key, Comment: pair.Value)))
            .ToList();

        foreach (var (sheet, index, address, comment) in threads)
        {
            var seed = string.Create(CultureInfo.InvariantCulture, $"{index}:{address.ToA1()}");
            _threads[(sheet, address)] = new CommentThreadIdentity(
                Unique(comment.Id, seed),
                [.. comment.Replies.Select((reply, position) => Unique(reply.Id, string.Create(CultureInfo.InvariantCulture, $"{seed}:{position}")))]);
        }

        var named = threads.SelectMany(thread => Named(thread.Comment)).ToList();
        foreach (var (_, account) in named)
            if (account is not null) Register(account);
        foreach (var (name, account) in named) PersonOf(name, account);
    }

    public IReadOnlyList<CommentPerson> People => _people;

    public CommentPerson PersonOf(string? name, CommentPerson? account)
    {
        if (account is not null && (name is null || string.Equals(name, account.Name, StringComparison.Ordinal))) return Register(account);
        var wanted = name ?? string.Empty;
        return _byName.TryGetValue(wanted, out var known)
            ? known
            : Register(new CommentPerson(Identifier("person:" + wanted), wanted.Length == 0 ? CommentPerson.UnknownName : wanted, wanted, CommentPerson.LocalProvider), wanted);
    }

    public CommentThreadIdentity ThreadOf(Worksheet sheet, CellAddress address) => _threads[(sheet, address)];

    public string MentionId(string commentId, int index) =>
        Identifier(string.Create(CultureInfo.InvariantCulture, $"{commentId}:mention:{index}"));

    private IEnumerable<(string? Name, CommentPerson? Account)> Named(CellComment comment) =>
        comment.Mentions.Concat(comment.Replies.SelectMany(reply => reply.Mentions))
            .Select(mention => ((string?)mention.Person, mention.Account))
            .Prepend((comment.Author, comment.Account))
            .Concat(comment.Replies.Select(reply => (reply.Author, reply.Account)));

    private CommentPerson Register(CommentPerson person, string? name = null)
    {
        if (_accounts.TryGetValue(person, out var known)) return known;
        var kept = person;
        for (var attempt = 1; !IsIdentifier(kept.Id) || !_personIds.Add(kept.Id); attempt++)
            kept = person with { Id = Identifier(string.Create(CultureInfo.InvariantCulture, $"person:{person.Name}:{person.ProviderId}:{person.UserId}:{attempt}")) };
        _accounts[person] = kept;
        _byName.TryAdd(name ?? person.Name, kept);
        _people.Add(kept);
        return kept;
    }

    private string Unique(string? id, string seed)
    {
        if (id is not null && IsIdentifier(id) && _used.Add(id)) return id;
        for (var attempt = 0; ; attempt++)
        {
            var candidate = Identifier(attempt == 0 ? seed : string.Create(CultureInfo.InvariantCulture, $"{seed}#{attempt}"));
            if (_used.Add(candidate)) return candidate;
        }
    }

    private static bool IsIdentifier(string id) => Guid.TryParseExact(id, "B", out _);

    private static string Identifier(string seed) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(seed)).AsSpan(0, 16)).ToString("B").ToUpperInvariant();
}
