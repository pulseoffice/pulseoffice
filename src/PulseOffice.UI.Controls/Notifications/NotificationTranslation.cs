using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Notifications;

public interface INotificationTranslation
{
    string MessageOf(NotificationRecord record);
}

public sealed partial class NotificationTranslation(ITextCatalog texts) : INotificationTranslation
{
    private const int MinimumLiteral = 4;

    private readonly ConcurrentDictionary<UiLanguage, Origins> _origins = new();

    public string MessageOf(NotificationRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var message = record.Notification.Message;
        if (record.Language is not { } posted || posted == texts.Language) return message;
        var origins = _origins.GetOrAdd(posted, Read);
        if (origins.Plain.TryGetValue(message, out var keys)) return Agreed(keys.Select(key => texts[key])) ?? message;
        return Agreed(origins.Match(message).Select(found => texts.Format(found.Key, found.Arguments))) ?? message;
    }

    private static string? Agreed(IEnumerable<string> candidates) =>
        candidates.Distinct(StringComparer.Ordinal).Take(2).ToList() is [var only] ? only : null;

    private Origins Read(UiLanguage language)
    {
        var plain = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var templates = new List<Template>();
        foreach (var key in texts.KeysIn(language))
        {
            var text = texts.In(language, key);
            if (Placeholder().IsMatch(text))
            {
                if (Pattern(text) is { } template) templates.Add(template with { Key = key });
            }
            else if (plain.TryGetValue(text, out var same)) same.Add(key);
            else plain[text] = [key];
        }
        return new Origins(plain, [.. templates.OrderByDescending(template => template.Literal)]);
    }

    private static Template? Pattern(string text)
    {
        var pattern = new StringBuilder("^");
        var seen = new HashSet<int>();
        var literal = 0;
        var last = 0;
        foreach (Match placeholder in Placeholder().Matches(text))
        {
            var between = text[last..placeholder.Index].Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
            literal += between.Length;
            pattern.Append(Regex.Escape(between));
            var index = int.Parse(placeholder.Groups[1].Value, CultureInfo.InvariantCulture);
            pattern.Append(seen.Add(index) ? $"(?<a{index}>.+?)" : $"\\k<a{index}>");
            last = placeholder.Index + placeholder.Length;
        }
        var tail = text[last..].Replace("{{", "{", StringComparison.Ordinal).Replace("}}", "}", StringComparison.Ordinal);
        literal += tail.Length;
        pattern.Append(Regex.Escape(tail)).Append('$');
        if (literal < MinimumLiteral || seen.Count == 0) return null;
        return new Template(string.Empty, new Regex(pattern.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant), literal, seen.Max() + 1);
    }

    [GeneratedRegex(@"(?<!\{)\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Placeholder();

    private sealed record Template(string Key, Regex Pattern, int Literal, int Count);

    private sealed record Found(string Key, object?[] Arguments);

    private sealed record Origins(IReadOnlyDictionary<string, List<string>> Plain, IReadOnlyList<Template> Templates)
    {
        public IReadOnlyList<Found> Match(string message)
        {
            var found = new List<Found>();
            var best = -1;
            foreach (var template in Templates)
            {
                if (template.Literal < best) break;
                if (template.Pattern.Match(message) is not { Success: true } match) continue;
                best = template.Literal;
                found.Add(new Found(template.Key, [.. Enumerable.Range(0, template.Count).Select(index => Argument(match.Groups[$"a{index}"]))]));
            }
            return found;
        }

        private static object Argument(Group captured) =>
            !captured.Success ? 1
            : int.TryParse(captured.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : captured.Value;
    }
}
