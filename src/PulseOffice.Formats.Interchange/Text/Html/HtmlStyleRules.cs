using System.Text;
using System.Text.RegularExpressions;

namespace PulseOffice.Formats.Interchange.Text.Html;

internal sealed partial class HtmlStyleRules(ICssDeclarations css)
{
    private const int MaximumRules = 4096;

    private static readonly HashSet<string> ScreenOnlyOnBody = new(StringComparer.OrdinalIgnoreCase)
    {
        "margin", "margin-left", "margin-right", "margin-top", "margin-bottom",
        "padding", "padding-left", "padding-right", "padding-top", "padding-bottom",
        "width", "max-width", "min-width",
    };

    private readonly List<StyleRule> _rules = [];

    public void Add(string sheet)
    {
        var text = Comments().Replace(sheet, " ");
        foreach (var block in text.Split('}'))
        {
            var open = block.IndexOf('{');
            if (open <= 0 || _rules.Count >= MaximumRules) continue;
            var declarations = css.Parse(block[(open + 1)..]);
            if (declarations.Count == 0) continue;
            foreach (var selector in block[..open].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var match = SimpleSelector().Match(selector);
                if (!match.Success) continue;
                var tag = match.Groups["tag"].Value is { Length: > 0 } named && named != "*" ? named.ToLowerInvariant() : null;
                var name = match.Groups["class"].Value is { Length: > 0 } found ? found : null;
                _rules.Add(new StyleRule(tag, name, declarations, (tag is null ? 0 : 1) + (name is null ? 0 : 10), _rules.Count));
            }
        }
    }

    public HtmlStartTag Apply(HtmlStartTag tag)
    {
        var isBody = tag.Name == "body";
        if (_rules.Count == 0 && !isBody) return tag;
        var classes = tag.Attribute("data-style") is { Length: > 0 }
            ? []
            : (tag.Attribute("class") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in _rules.Where(rule => (rule.Tag is null || rule.Tag == tag.Name) && (rule.Class is null || classes.Contains(rule.Class, StringComparer.Ordinal)))
            .OrderBy(rule => rule.Specificity).ThenBy(rule => rule.Order))
            foreach (var (key, value) in rule.Declarations) merged[key] = value;
        foreach (var (key, value) in css.Parse(tag.Attribute("style"))) merged[key] = value;
        if (isBody) foreach (var key in merged.Keys.Where(ScreenOnlyOnBody.Contains).ToList()) merged.Remove(key);
        var style = new StringBuilder();
        foreach (var (key, value) in merged) style.Append(key).Append(':').Append(value).Append(';');
        var attributes = new Dictionary<string, string>(tag.Attributes, StringComparer.Ordinal) { ["style"] = style.ToString() };
        return tag with { Attributes = attributes };
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comments();

    [GeneratedRegex(@"^(?<tag>\*|[A-Za-z][A-Za-z0-9]*)?(?:\.(?<class>[A-Za-z_][\w-]*))?$")]
    private static partial Regex SimpleSelector();

    private sealed record StyleRule(string? Tag, string? Class, IReadOnlyDictionary<string, string> Declarations, int Specificity, int Order);
}
