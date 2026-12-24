using System.Text;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Sheet = PulseOffice.Sheets.Worksheet;
using Tc = DocumentFormat.OpenXml.Office2019.Excel.ThreadedComments;

namespace PulseOffice.Formats.OpenXml;

internal sealed class XlsxThreadedComments(OoxmlTextEscape escape) : IXlsxSheetPartReader
{
    public const int MaximumReplies = 10_000;

    public const string LegacyAuthorPrefix = "tc=";

    private readonly CommentMentions _mentions = new();
    private readonly RecordedMoments _moments = new();

    public void Read(WorksheetPart part, Sheet sheet, XlsxReadContext context)
    {
        var entries = part.WorksheetThreadedCommentsParts
            .SelectMany(threads => threads.ThreadedComments?.Elements<Tc.ThreadedComment>() ?? [])
            .ToList();
        if (entries.Count == 0) return;

        var people = People(part);
        var threads = new Dictionary<CellAddress, (Tc.ThreadedComment Root, List<Tc.ThreadedComment> Replies)>();
        foreach (var entry in entries)
        {
            if (entry.Ref?.Value is not { } reference || !CellAddress.TryParseA1(reference, out var address)) continue;
            if (threads.TryGetValue(address, out var thread))
            {
                if (thread.Replies.Count < MaximumReplies) thread.Replies.Add(entry);
                continue;
            }
            threads[address] = (entry, []);
        }

        foreach (var (address, (root, replies)) in threads)
        {
            var legacy = sheet.Comments.GetValueOrDefault(address);
            sheet.Comments[address] = new CellComment
            {
                Text = Text(root),
                Kind = CommentKind.Thread,
                Id = root.Id?.Value,
                Author = Person(root, people)?.AuthorName,
                Account = Person(root, people),
                Mentions = Mentions(root, people),
                CreatedAt = Created(root),
                IsAlwaysVisible = legacy?.IsAlwaysVisible ?? false,
                Box = legacy?.Box,
                IsResolved = root.Done?.Value == true,
                Replies =
                [
                    .. replies.Select(reply => new CommentReply
                    {
                        Text = Text(reply),
                        Id = reply.Id?.Value,
                        Author = Person(reply, people)?.AuthorName,
                        Account = Person(reply, people),
                        CreatedAt = Created(reply),
                        Mentions = Mentions(reply, people),
                    }),
                ],
            };
        }
    }

    public void Write(WorksheetPart part, Sheet sheet, ICommentIdentities identities)
    {
        var threads = sheet.Comments.Where(pair => pair.Value.IsThread).OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column).ToList();
        if (threads.Count == 0) return;

        WritePeople(part, identities);
        var entries = new List<Tc.ThreadedComment>();
        foreach (var (address, comment) in threads)
        {
            var thread = identities.ThreadOf(sheet, address);
            var root = Entry(address, thread.Id, comment.Text, identities.PersonOf(comment.Author, comment.Account), comment.CreatedAt, comment.Mentions, identities);
            if (comment.IsResolved) root.Done = true;
            entries.Add(root);
            for (var index = 0; index < comment.Replies.Count; index++)
            {
                var reply = comment.Replies[index];
                var entry = Entry(address, thread.Replies[index], reply.Text, identities.PersonOf(reply.Author, reply.Account), reply.CreatedAt, reply.Mentions, identities);
                entry.ParentId = thread.Id;
                entries.Add(entry);
            }
        }

        var threadsPart = part.AddNewPart<WorksheetThreadedCommentsPart>();
        threadsPart.ThreadedComments = new Tc.ThreadedComments(entries);
        threadsPart.ThreadedComments.Save();
    }

    public string LegacyText(CellComment comment)
    {
        var text = new StringBuilder("[Threaded comment]\n\nYour version of Excel allows you to read this threaded comment; however, any edits to it will get removed if the file is opened in a newer version of Excel. Learn more: https://go.microsoft.com/fwlink/?linkid=870924\n\nComment:\n    ");
        text.Append(comment.Text);
        foreach (var reply in comment.Replies) text.Append("\nReply:\n    ").Append(reply.Text);
        return text.ToString();
    }

    private Tc.ThreadedComment Entry(CellAddress address, string id, string text, CommentPerson author, DateTimeOffset? created, IEnumerable<CommentMention> mentions, ICommentIdentities identities)
    {
        var entry = new Tc.ThreadedComment(new Tc.ThreadedCommentText(escape.Encode(text)))
        {
            Ref = address.ToA1(),
            Id = id,
            PersonId = author.Id,
        };
        if (created is { } moment) entry.DT = moment.UtcDateTime;
        var kept = _mentions.Kept(text, mentions);
        if (kept.Count > 0)
            entry.ThreadedCommentMentions = new Tc.ThreadedCommentMentions(kept.Select((mention, index) => new Tc.Mention
            {
                MentionpersonId = identities.PersonOf(mention.Person, mention.Account).Id,
                MentionId = identities.MentionId(id, index),
                StartIndex = (uint)mention.Start,
                Length = (uint)mention.Length,
            }));
        return entry;
    }

    private void WritePeople(WorksheetPart part, ICommentIdentities identities)
    {
        var workbook = part.GetParentParts().OfType<WorkbookPart>().First();
        if (workbook.WorkbookPersonParts.Any()) return;
        var people = workbook.AddNewPart<WorkbookPersonPart>();
        people.PersonList = new Tc.PersonList(identities.People.Select(person => new Tc.Person
        {
            DisplayName = person.Name,
            Id = person.Id,
            UserId = person.UserId,
            ProviderId = person.ProviderId,
        }));
        people.PersonList.Save();
    }

    private Dictionary<string, CommentPerson> People(WorksheetPart part)
    {
        var people = new Dictionary<string, CommentPerson>(StringComparer.OrdinalIgnoreCase);
        foreach (var workbook in part.GetParentParts().OfType<WorkbookPart>())
            foreach (var person in workbook.WorkbookPersonParts.SelectMany(persons => persons.PersonList?.Elements<Tc.Person>() ?? []))
                if (person.Id?.Value is { Length: > 0 } id && person.DisplayName?.Value is { Length: > 0 } name)
                    people.TryAdd(id, new CommentPerson(id, name, person.UserId?.Value ?? name, person.ProviderId?.Value ?? CommentPerson.LocalProvider));
        return people;
    }

    private DateTimeOffset? Created(Tc.ThreadedComment comment) =>
        comment.DT?.InnerText is { } created ? _moments.ReadUniversal(created) : null;

    private CommentPerson? Person(Tc.ThreadedComment comment, Dictionary<string, CommentPerson> people) =>
        comment.PersonId?.Value is { } id ? people.GetValueOrDefault(id) : null;

    private IReadOnlyList<CommentMention> Mentions(Tc.ThreadedComment comment, Dictionary<string, CommentPerson> people) =>
        _mentions.Kept(Text(comment), (comment.ThreadedCommentMentions?.Elements<Tc.Mention>() ?? [])
            .Where(mention => mention.StartIndex?.Value is not null && mention.Length?.Value is not null && mention.MentionpersonId?.Value is { } person && people.ContainsKey(person))
            .Select(mention => (Mention: mention, Person: people[mention.MentionpersonId!.Value!]))
            .Select(found => new CommentMention((int)Math.Min(found.Mention.StartIndex!.Value, (uint)int.MaxValue), (int)Math.Min(found.Mention.Length!.Value, (uint)int.MaxValue), found.Person.Name, found.Person)));

    private string Text(Tc.ThreadedComment comment) => escape.Decode(comment.ThreadedCommentText?.Text ?? string.Empty);
}
