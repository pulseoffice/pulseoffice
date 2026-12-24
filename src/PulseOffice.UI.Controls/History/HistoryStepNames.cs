using System.Globalization;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.History;

public interface IHistoryStepNames
{
    string Title(string description);

    string Phrase(string description);

    bool IsTyping(string description);

    bool IsNamed(string description);
}

public sealed class HistoryStepNames(ITextCatalog texts) : IHistoryStepNames
{
    private const string TypingStep = "typing";

    private static readonly IReadOnlyDictionary<string, string> Families = new (string Family, string[] Steps)[]
    {
        ("typing",
        [
            "word-completion", "direct-cursor",
        ]),
        ("cut",
        [
            "cut",
        ]),
        ("paste",
        [
            "paste-unformatted", "paste-table-rows", "paste-table-columns",
        ]),
        ("move",
        [
            "move", "sort-paragraphs",
        ]),
        ("replace",
        [
            "replace",
        ]),
        ("autocorrect",
        [
            "autoformat", "autotext",
        ]),
        ("paragraphFormat",
        [
            "page-start", "paragraph-outline",
        ]),
        ("list",
        [
            "list-demote", "list-promote", "list-move-down", "list-move-up", "list-numbered", "list-unnumbered",
        ]),
        ("language",
        [
            "language",
        ]),
        ("hyphenate",
        [
            "hyphenate",
        ]),
        ("styles",
        [
            "style-link", "style-new-frame", "style-new-table",
        ]),
        ("theme",
        [
            "theme", "theme-font",
        ]),
        ("page",
        [
            "page-number",
        ]),
        ("break",
        [
            "find-break",
        ]),
        ("titlePage",
        [
            "title-page", "title-page-style",
        ]),
        ("section",
        [
            "sections",
        ]),
        ("bookmark",
        [
            "bookmark", "delete-bookmark", "rename-bookmark", "heading-bookmark",
        ]),
        ("link",
        [
            "update-links", "range-link-update", "range-link-source", "range-link-break",
        ]),
        ("comment",
        [
            "comment-change", "format-comments",
        ]),
        ("note",
        [
            "note", "remove-note",
        ]),
        ("field",
        [
            "file-name-fields",
        ]),
        ("index",
        [
            "index-entry-edit",
            "index-concordance",
        ]),
        ("object",
        [
            "draw", "insert-envelope", "envelope-style",
        ]),
        ("objectChange",
        [
            "group-objects", "ungroup-objects", "merge-shapes",
        ]),
        ("line",
        [
            "horizontal-line", "horizontal-line-style",
        ]),
        ("tableFormat",
        [
            "set-table-banding", "set-table-cell-direction", "set-table-placement", "set-table-width", "cell-number-format", "set-table-cell-padding", "table-format",
        ]),
        ("cellProtection",
        [
            "protect-cells", "unprotect-cells",
        ]),
        ("control",
        [
            "choose-content-control", "content-control-properties", "date-content-control", "fill-content-control", "insert-content-control",
            "picture-content-control", "refill-content-control", "remove-content-control", "toggle-content-control",
        ]),
        ("changes",
        [
            "accept-change", "reject-change", "reinstate-change",
        ]),
        ("tracked",
        [
            "track-deletion", "track-insertion", "track-format", "track-paragraph-format", "track-note-deletion", "track-prune",
        ]),
        ("merge",
        [
            "merge-documents", "compare-documents", "merge-record",
        ]),
        ("subdocument",
        [
            "subdocument-insert", "subdocument-unlink", "subdocument-update",
        ]),
        ("redact",
        [
            "auto-redact", "redact-metadata",
        ]),
        ("deleteUnusedLayouts",
        [
            "delete-unused-layouts",
        ]),
        ("deleteUnusedMasters",
        [
            "delete-unused-masters",
        ]),
        ("placeholderFormat",
        [
            "placeholder-format",
        ]),
    }.SelectMany(group => group.Steps.Select(step => (step, group.Family))).ToDictionary(entry => entry.step, entry => entry.Family, StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, string> ScriptSteps = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Write"] = "history.script.write",
        ["WriteRange"] = "history.script.write",
        ["Clear"] = "history.cell.clear",
        ["Format"] = "history.script.format",
        ["StyleName"] = "history.script.cellStyle",
        ["ColumnWidth"] = "history.column.width",
        ["RowHeight"] = "history.row.height",
        ["HideRows"] = "history.script.hideRows",
        ["ShowRows"] = "history.script.showRows",
        ["Structure"] = "history.script.structure",
        ["Replace"] = "history.script.replace",
        ["Paste"] = "history.script.paste",
        ["Sort"] = "history.ledger.sort",
        ["AddChart"] = "history.script.chart",
        ["AddShape"] = "history.shape.insert",
        ["RemoveObject"] = "history.object.delete",
        ["ConditionalRule"] = "history.script.conditional",
        ["ConditionalRules"] = "history.script.conditional",
        ["Comment"] = "history.script.commentAdd",
        ["AddComment"] = "history.script.commentAdd",
        ["RemoveComment"] = "history.script.commentRemove",
        ["ReplyComment"] = "history.script.commentReply",
        ["ResolveComment"] = "history.comment.resolve",
        ["ShowComment"] = "history.script.commentShow",
    };

    public string Title(string description)
    {
        var phrase = Phrase(description);
        return phrase.Length == 0 ? phrase : char.ToUpper(phrase[0], CultureInfo.CurrentCulture) + phrase[1..];
    }

    public string Phrase(string description) => WithoutEllipsis(Named(description));

    private string Named(string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        if (texts.Contains("history.folio." + description)) return texts["history.folio." + description];
        if (Families.TryGetValue(description, out var family)) return texts[$"history.step.{family}"];
        if (ScriptSteps.TryGetValue(description, out var script)) return texts[script];
        return description.Length == 0 || IsIdentifier(description) ? texts["history.panel.unnamed"] : description;
    }

    public bool IsNamed(string description) =>
        texts.Contains("history.folio." + description) || Families.ContainsKey(description) || ScriptSteps.ContainsKey(description);

    public bool IsTyping(string description) => description == TypingStep;

    private static string WithoutEllipsis(string phrase)
    {
        var trimmed = phrase.TrimEnd();
        while (trimmed.EndsWith('…') || trimmed.EndsWith("...", StringComparison.Ordinal))
            trimmed = trimmed[..^(trimmed.EndsWith('…') ? 1 : 3)].TrimEnd();
        return trimmed.Length > 0 ? trimmed : phrase;
    }

    private static bool IsIdentifier(string description) =>
        description.Contains('-') && description.All(character => character is '-' or (>= 'a' and <= 'z'));
}
