using System.Runtime.CompilerServices;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Fields;

public enum MergeCommandType
{
    Table,
    Query,
    Command,
}

public enum MergeDocumentKind
{
    Letters,
    Labels,
    Envelopes,
}

public sealed record MailMergeSource(string Database, string Command, MergeCommandType Type)
{
    public string? ConnectionId { get; init; }

    public MergeDocumentKind Kind { get; init; }

    public bool IsFile => ConnectionId is null && Command.Length == 0 && Database.Length > 0;
}

public sealed record MergeData(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<string>> Rows)
{
    public static readonly MergeData Empty = new([], []);

    public string? Value(int row, string column)
    {
        if (row < 0 || row >= Rows.Count) return null;
        var index = -1;
        for (var i = 0; i < Columns.Count; i++)
            if (string.Equals(Columns[i], column, StringComparison.OrdinalIgnoreCase))
            {
                index = i;
                break;
            }
        return index < 0 || index >= Rows[row].Count ? null : Rows[row][index];
    }
}

public interface IMergeRecords
{
    MergeData? Data(TextDocument document);

    void Load(TextDocument document, MergeData data);

    int Current(TextDocument document);

    void Move(TextDocument document, int row);

    bool Previewing(TextDocument document);

    void Preview(TextDocument document, bool on);
}

public sealed class MergeRecords : IMergeRecords
{
    private readonly ConditionalWeakTable<TextDocument, State> _states = [];

    public MergeData? Data(TextDocument document) => Find(document)?.Data;

    public void Load(TextDocument document, MergeData data)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(data);
        _states.AddOrUpdate(document, new State { Data = data });
    }

    public int Current(TextDocument document) => Find(document)?.Row ?? 0;

    public void Move(TextDocument document, int row)
    {
        if (Find(document) is not { } state) return;
        state.Row = Math.Clamp(row, 0, Math.Max(0, state.Data.Rows.Count - 1));
    }

    public bool Previewing(TextDocument document) => Find(document)?.Preview ?? false;

    public void Preview(TextDocument document, bool on)
    {
        if (Find(document) is { } state) state.Preview = on;
    }

    private State? Find(TextDocument document) => _states.TryGetValue(document, out var state) ? state : null;

    private sealed class State
    {
        public required MergeData Data { get; init; }

        public int Row { get; set; }

        public bool Preview { get; set; }
    }
}

public interface IMergePlaceholder
{
    string For(string column);
}

public sealed class GuillemetPlaceholder : IMergePlaceholder
{
    public string For(string column) => "«" + column + "»";
}

public sealed class MergeFieldSource(IMergeRecords records, IMergePlaceholder placeholder, IMergeValueFormat shown, ITextCultures cultures, IFieldCondition conditions, IMergeVariables merged) : IFieldValueSource
{
    public IReadOnlyCollection<TextFieldKind> Kinds { get; } =
        [TextFieldKind.Database, TextFieldKind.MergeNext, TextFieldKind.MergeNextIf, TextFieldKind.MergeSkipIf, TextFieldKind.MergeRecord, TextFieldKind.MergeSequence];

    public FieldValue? Evaluate(TextRun run, FieldContext context)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(context);
        var document = context.Document;
        var data = records.Previewing(document) ? records.Data(document) : null;
        var row = records.Current(document) + context.MergeAdvance;
        switch (run.Field)
        {
            case TextFieldKind.MergeNext:
                context.MergeAdvance++;
                return new FieldValue(data is null ? placeholder.For("NEXT") : string.Empty);
            case TextFieldKind.MergeNextIf:
                if (data is not null && conditions.Holds(run.FieldArgument, merged.With(document, document.Variables, data, row))) context.MergeAdvance++;
                return new FieldValue(data is null ? placeholder.For("NEXTIF") : string.Empty);
            case TextFieldKind.MergeSkipIf:
                return new FieldValue(data is null ? placeholder.For("SKIPIF") : string.Empty);
            case TextFieldKind.MergeRecord:
                return new FieldValue(data is null ? placeholder.For("MERGEREC") : (row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            case TextFieldKind.MergeSequence:
                return new FieldValue(data is null ? placeholder.For("MERGESEQ") : (records.Current(document) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        if (run.FieldArgument is not { Length: > 0 } column) return null;
        if (data is not null && data.Value(row, column) is { } value)
            return new FieldValue(shown.Shown(value, run.FieldDetail, cultures.For(run.Language, document.Language)));
        return new FieldValue(placeholder.For(column));
    }
}

public interface IMergeVariables
{
    IReadOnlyDictionary<string, string> With(TextDocument document, IReadOnlyDictionary<string, string> variables, MergeData data, int row);

    bool Mentions(string? condition, TextDocument document, MergeData data);
}

public sealed partial class MergeVariables : IMergeVariables
{
    public IReadOnlyDictionary<string, string> With(TextDocument document, IReadOnlyDictionary<string, string> variables, MergeData data, int row)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(data);
        var merged = new Dictionary<string, string>(variables, StringComparer.Ordinal);
        foreach (var name in Names(document, data))
            merged[name.Key] = data.Value(row, name.Value) ?? string.Empty;
        return merged;
    }

    public bool Mentions(string? condition, TextDocument document, MergeData data)
    {
        if (string.IsNullOrWhiteSpace(condition) || data.Columns.Count == 0) return false;
        var names = new HashSet<string>(Names(document, data).Select(name => name.Key), StringComparer.Ordinal);
        return Words().Matches(condition).Any(match => names.Contains(match.Value));
    }

    private IEnumerable<KeyValuePair<string, string>> Names(TextDocument document, MergeData data)
    {
        var source = document.MergeSource;
        foreach (var column in data.Columns)
        {
            yield return new(column, column);
            if (source is { Database.Length: > 0, Command.Length: > 0 }) yield return new(source.Database + "." + source.Command + "." + column, column);
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"[\p{L}_][\p{L}\p{Nd}_.]*")]
    private static partial System.Text.RegularExpressions.Regex Words();
}

public sealed record MergeLetter(TextDocument Document, int Row);

public interface IMailMergeEngine
{
    IReadOnlyList<string> Fields(TextDocument template);

    TextDocument Record(TextDocument template, MergeData data, int row, int sequence = 0);

    IReadOnlyList<int> Starts(TextDocument template, MergeData data, IReadOnlyList<int> rows);

    IReadOnlyList<MergeLetter> Letters(TextDocument template, MergeData data, IReadOnlyList<int> rows);

    TextDocument Combine(TextDocument template, MergeData data, IReadOnlyList<int> rows);

    TextDocument Join(TextDocument template, MergeData data, IReadOnlyList<MergeLetter> letters);
}

public sealed class MailMergeEngine(
    IStoryCatalog stories,
    IFieldRunRewriter rewriter,
    IFragmentExtractor extractor,
    IFragmentPaster paster,
    IFieldCondition conditions,
    IMergeVariables merged,
    IMergePageStyles pages,
    IMergeValueFormat shown,
    ITextCultures cultures) : IMailMergeEngine
{
    private sealed class Cursor(TextDocument template, MergeData data, IReadOnlyList<int> rows, IMergeVariables merged)
    {
        public int Position { get; set; }

        public int Sequence { get; set; }

        public bool Skipped { get; set; }

        public int Row => Position < rows.Count ? rows[Position] : -1;

        public bool Exhausted => Position >= rows.Count;

        public IReadOnlyDictionary<string, string> Variables => merged.With(template, template.Variables, data, Row);
    }

    public IReadOnlyList<string> Fields(TextDocument template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return [.. stories.Paragraphs(template)
            .SelectMany(paragraph => paragraph.Content.Runs)
            .Where(run => run.Field == TextFieldKind.Database && run.FieldArgument is { Length: > 0 })
            .Select(run => run.FieldArgument!)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public TextDocument Record(TextDocument template, MergeData data, int row, int sequence = 0)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);
        IReadOnlyList<int> rows = row < 0 || row >= data.Rows.Count ? [row] : [.. Enumerable.Range(row, data.Rows.Count - row)];
        return Letter(template, new Cursor(template, data, rows, merged) { Sequence = sequence }, data);
    }

    public IReadOnlyList<int> Starts(TextDocument template, MergeData data, IReadOnlyList<int> rows)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(rows);
        var merging = stories.Paragraphs(template).Select(paragraph => paragraph.Content.Runs).Where(runs => Merges(runs, template, data)).ToList();
        var cursor = new Cursor(template, data, rows, merged);
        var starts = new List<int>();
        while (!cursor.Exhausted)
        {
            var first = cursor.Row;
            cursor.Skipped = false;
            foreach (var runs in merging)
                foreach (var run in runs) Resolved(run, template, data, cursor);
            cursor.Position++;
            if (cursor.Skipped) continue;
            starts.Add(first);
            cursor.Sequence++;
        }
        return starts;
    }

    private bool Merges(IReadOnlyList<TextRun> runs, TextDocument template, MergeData data) =>
        runs.Any(run => run.Field == TextFieldKind.Database || RecordControl(run) || Conditional(run, template, data));

    public IReadOnlyList<MergeLetter> Letters(TextDocument template, MergeData data, IReadOnlyList<int> rows)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(rows);
        var cursor = new Cursor(template, data, rows, merged);
        var letters = new List<MergeLetter>();
        while (!cursor.Exhausted)
        {
            var first = cursor.Row;
            cursor.Skipped = false;
            var document = Letter(template, cursor, data);
            cursor.Position++;
            if (cursor.Skipped) continue;
            letters.Add(new MergeLetter(document, first));
            cursor.Sequence++;
        }
        return letters;
    }

    private TextDocument Letter(TextDocument template, Cursor cursor, MergeData data)
    {
        var copy = template.Clone();
        foreach (var paragraph in stories.Paragraphs(copy).ToList())
        {
            var runs = paragraph.Content.Runs;
            if (!Merges(runs, template, data)) continue;
            var replaced = runs.Select(run => Resolved(run, template, data, cursor)).ToList();
            paragraph.State = rewriter.Rewrite(paragraph.State, replaced);
        }
        copy.MergeSource = null;
        return copy;
    }

    private bool RecordControl(TextRun run) =>
        run.Field is TextFieldKind.MergeNext or TextFieldKind.MergeNextIf or TextFieldKind.MergeSkipIf or TextFieldKind.MergeRecord or TextFieldKind.MergeSequence;

    private bool Conditional(TextRun run, TextDocument template, MergeData data) =>
        run.Field is TextFieldKind.ConditionalText or TextFieldKind.HiddenText or TextFieldKind.HiddenParagraph
        && merged.Mentions(run.FieldArgument, template, data);

    private TextRun Resolved(TextRun run, TextDocument template, MergeData data, Cursor cursor)
    {
        switch (run.Field)
        {
            case TextFieldKind.Database:
                return Plain(run, shown.Shown(data.Value(cursor.Row, run.FieldArgument ?? string.Empty), run.FieldDetail, cultures.For(run.Language, template.Language)));
            case TextFieldKind.MergeNext:
                cursor.Position++;
                return Plain(run, string.Empty);
            case TextFieldKind.MergeNextIf:
                if (conditions.Holds(run.FieldArgument, cursor.Variables)) cursor.Position++;
                return Plain(run, string.Empty);
            case TextFieldKind.MergeSkipIf:
                if (conditions.Holds(run.FieldArgument, cursor.Variables)) cursor.Skipped = true;
                return Plain(run, string.Empty);
            case TextFieldKind.MergeRecord:
                return Plain(run, cursor.Row < 0 ? string.Empty : (cursor.Row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
            case TextFieldKind.MergeSequence:
                return Plain(run, (cursor.Sequence + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        if (!Conditional(run, template, data)) return run;
        var holds = conditions.Holds(run.FieldArgument, cursor.Variables);
        return run.Field switch
        {
            TextFieldKind.ConditionalText => Plain(run, holds ? run.FieldDetail?.WhenTrue ?? string.Empty : run.FieldDetail?.WhenFalse ?? string.Empty) with { Hidden = null },
            TextFieldKind.HiddenText => Plain(run, holds ? string.Empty : run.FieldDetail?.WhenTrue ?? run.Text) with { Hidden = null },
            _ => run with { FieldArgument = holds ? "1" : "0", Hidden = holds },
        };
    }

    private TextRun Plain(TextRun run, string text) => run with { Text = text, Field = TextFieldKind.None, FieldArgument = null, FieldDetail = null };

    public TextDocument Combine(TextDocument template, MergeData data, IReadOnlyList<int> rows)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);
        return Join(template, data, Letters(template, data, rows));
    }

    public TextDocument Join(TextDocument template, MergeData data, IReadOnlyList<MergeLetter> letters)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(letters);
        if (letters.Count == 0) return Record(template, data, -1);
        var combined = letters[0].Document;
        var history = new PulseOffice.Document.Commands.UndoStack();
        foreach (var letter in letters.Skip(1))
        {
            var record = letter.Document;
            if (record.Body.Blocks.Count == 0) continue;
            if (record.Body.Blocks[0] is not ParagraphBlock) record.Body.Replace([new ParagraphBlock(record.NextId("p"), string.Empty), .. record.Body.Blocks]);
            if (record.Body.Blocks[^1] is not ParagraphBlock) record.Body.Replace([.. record.Body.Blocks, new ParagraphBlock(record.NextId("p"), string.Empty)]);
            var first = (ParagraphBlock)record.Body.Blocks[0];
            var last = (ParagraphBlock)record.Body.Blocks[^1];
            var fragment = extractor.Copy(record, new DocumentRange(new DocumentPosition(first.Id, 0), new DocumentPosition(last.Id, last.Length)));
            var ordinal = letter.Row + 1;
            var renamed = pages.Adopt(combined, template, record, data, ordinal);
            var style = renamed.GetValueOrDefault(first.Content.PageStyleName ?? record.InitialPageStyle);
            var opener = new ParagraphBlock(combined.NextId("p"), Emptied(first.Content) with { PageBreakBefore = true, PageStyleName = style ?? first.Content.PageStyleName });
            combined.Body.Replace([.. combined.Body.Blocks, opener]);
            var start = combined.Body.Blocks.Count - 1;
            paster.Paste(combined, history, new DocumentPosition(opener.Id, 0), fragment);
            Rename(combined.Body.Blocks.Skip(start), renamed);
        }
        return combined;
    }

    private void Rename(IEnumerable<Block> blocks, IReadOnlyDictionary<string, string> renamed)
    {
        if (renamed.Count == 0) return;
        foreach (var paragraph in blocks.OfType<ParagraphBlock>())
            if (paragraph.Content.PageStyleName is { } name && renamed.TryGetValue(name, out var clone))
                paragraph.State = paragraph.State with { Content = paragraph.Content with { PageStyleName = clone } };
    }

    private TextParagraph Emptied(TextParagraph content) => content with { Text = string.Empty, Runs = [] };

}
