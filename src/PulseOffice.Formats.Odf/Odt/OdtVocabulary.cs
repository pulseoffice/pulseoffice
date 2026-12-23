using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed record OdtFieldEntry(TextFieldKind Kind, XName Element, XName? Argument, IReadOnlyList<XAttribute> Fixed);

internal sealed record OdtFieldRead(TextFieldKind Kind, string? Argument, FieldDetail? Detail);

internal sealed class OdtFieldTable(OdtPreservedFields preserved, PulseOffice.Formats.Odf.TextCodecs.IOdfParagraphText text, OdtDatePictures dates) : OdtXml
{
    private readonly IReadOnlyList<OdtFieldEntry> _entries =
    [
        new(TextFieldKind.PageNumber, Text + "page-number", null, [new XAttribute(Text + "select-page", "current")]),
        new(TextFieldKind.SlideNumber, Text + "page-number", null, [new XAttribute(Text + "select-page", "current"), new XAttribute(OdtNamespaces.Pulse + "field", "slide-number")]),
        new(TextFieldKind.PageCount, Text + "page-count", null, []),
        new(TextFieldKind.SlideCount, Text + "page-count", null, [new XAttribute(OdtNamespaces.Pulse + "field", "slide-count")]),
        new(TextFieldKind.SectionPageCount, Text + "page-count", null, [new XAttribute(OdtNamespaces.Pulse + "field", "section-page-count")]),
        new(TextFieldKind.SectionNumber, OdtNamespaces.Pulse + "section-number", null, []),
        new(TextFieldKind.SlideTitle, Loext + "page-name", null, []),
        new(TextFieldKind.Title, Text + "title", null, []),
        new(TextFieldKind.Subject, Text + "subject", null, []),
        new(TextFieldKind.Description, Text + "description", null, []),
        new(TextFieldKind.Keywords, Text + "keywords", null, []),
        new(TextFieldKind.WordCount, Text + "word-count", null, []),
        new(TextFieldKind.CharacterCount, Text + "character-count", null, []),
        new(TextFieldKind.ParagraphCount, Text + "paragraph-count", null, []),
        new(TextFieldKind.TableCount, Text + "table-count", null, []),
        new(TextFieldKind.ImageCount, Text + "image-count", null, []),
        new(TextFieldKind.ObjectCount, Text + "object-count", null, []),
        new(TextFieldKind.Reference, Text + "reference-ref", Text + "ref-name", []),
        new(TextFieldKind.Bookmark, Text + "bookmark-ref", Text + "ref-name", []),
        new(TextFieldKind.NoteReference, Text + "note-ref", Text + "ref-name", [new XAttribute(Text + "note-class", "footnote")]),
        new(TextFieldKind.Variable, Text + "user-field-get", Text + "name", []),
        new(TextFieldKind.VariableSet, Text + "variable-set", Text + "name", [new XAttribute(Office + "value-type", "string")]),
        new(TextFieldKind.ConditionalText, Text + "conditional-text", Text + "condition", []),
        new(TextFieldKind.HiddenText, Text + "hidden-text", Text + "condition", []),
        new(TextFieldKind.HiddenParagraph, Text + "hidden-paragraph", Text + "condition", []),
        new(TextFieldKind.CustomProperty, Text + "user-defined", Text + "name", []),
        new(TextFieldKind.Database, Text + "database-display", Text + "column-name", []),
        new(TextFieldKind.MergeNextIf, Text + "database-next", Text + "condition", []),
        new(TextFieldKind.MergeNext, Text + "database-next", null, [new XAttribute(Text + "condition", "ooow:true")]),
        new(TextFieldKind.MergeRecord, Text + "database-row-number", null, [new XAttribute(Style + "num-format", "1")]),
        new(TextFieldKind.MergeSkipIf, OdtNamespaces.Pulse + "merge-skip-if", Text + "condition", []),
        new(TextFieldKind.MergeSequence, OdtNamespaces.Pulse + "merge-sequence", null, []),
        new(TextFieldKind.Sequence, Text + "sequence", Text + "name", [new XAttribute(Style + "num-format", "1")]),
        new(TextFieldKind.Chapter, Text + "chapter", Text + "display", [new XAttribute(Text + "outline-level", "1")]),
        new(TextFieldKind.Author, Text + "author-name", null, []),
        new(TextFieldKind.FileName, Text + "file-name", null, [new XAttribute(Text + "display", "name-and-extension")]),
        new(TextFieldKind.Date, Text + "date", null, []),
        new(TextFieldKind.Time, Text + "time", null, []),
        new(TextFieldKind.ModifiedDate, Text + "modification-date", null, []),
        new(TextFieldKind.CreatedDate, Text + "creation-date", null, []),
    ];

    private readonly IReadOnlyList<(XName Element, TextFieldKind Kind)> _aliases =
    [
        (Text + "initial-creator", TextFieldKind.Author),
        (Text + "creator", TextFieldKind.Author),
        (Text + "variable-get", TextFieldKind.Variable),
        (Text + "user-field-get", TextFieldKind.Variable),
        (Text + "page-continuation", TextFieldKind.PageNumber),
        (Text + "sequence-ref", TextFieldKind.Bookmark),
    ];

    private readonly IReadOnlyList<string> _referenceFormats = ["page", "chapter", "direction", "text", "category-and-value", "caption", "value", "number", "number-no-context", "number-all-superior"];

    public XElement? Build(TextRun run, string shown, OdtWriteSession session)
    {
        var document = session.Document;
        var kind = run.Field;
        var argument = run.FieldArgument;
        if (kind == TextFieldKind.Sender) return Sender(run, shown);
        if (kind == TextFieldKind.Preserved) return preserved.Build(run, shown);
        var entry = _entries.FirstOrDefault(e => e.Kind == kind);
        if (entry is null) return kind == TextFieldKind.Citation ? Citation(run, shown, document) : null;
        var element = new XElement(kind == TextFieldKind.Variable && argument is not null && !document.Variables.ContainsKey(argument) ? Text + "variable-get" : entry.Element,
            entry.Fixed.Select(attribute => new XAttribute(attribute)));
        if (entry.Argument is { } name && argument is not null) element.SetAttributeValue(name, Conditioned(kind) ? "ooow:" + argument : argument);
        else if (argument is not null) element.SetAttributeValue(Pt + "argument", argument);
        if (kind == TextFieldKind.Chapter && argument is null) element.SetAttributeValue(Text + "display", "name");
        if (kind == TextFieldKind.Sequence && argument is { Length: > 0 }) element.SetAttributeValue(Text + "formula", "ooow:" + argument + "+1");
        if (kind == TextFieldKind.Sequence && run.FieldDetail?.Format is { Length: > 0 } reference) element.SetAttributeValue(Text + "ref-name", reference);
        if (kind == TextFieldKind.Bookmark && argument is not null && session.IsSequenceReference(argument, SequenceReferences) && !HasBookmark(document, argument))
            element.Name = Text + "sequence-ref";
        if (kind is TextFieldKind.Database or TextFieldKind.MergeNext or TextFieldKind.MergeNextIf or TextFieldKind.MergeRecord) Database(element, document.MergeSource);
        Detail(element, run, shown, session);
        if (kind is not (TextFieldKind.HiddenParagraph or TextFieldKind.MergeNext or TextFieldKind.MergeNextIf or TextFieldKind.MergeSkipIf)) AddShown(element, shown);
        return element;
    }

    private bool Conditioned(TextFieldKind kind) =>
        kind is TextFieldKind.ConditionalText or TextFieldKind.HiddenText or TextFieldKind.HiddenParagraph or TextFieldKind.MergeNextIf or TextFieldKind.MergeSkipIf;

    private readonly TokenMap<PulseOffice.Documents.Fields.MergeCommandType> _commandTypes = new(PulseOffice.Documents.Fields.MergeCommandType.Table, "table",
        (PulseOffice.Documents.Fields.MergeCommandType.Table, "table"), (PulseOffice.Documents.Fields.MergeCommandType.Query, "query"), (PulseOffice.Documents.Fields.MergeCommandType.Command, "command"));

    private void Database(XElement element, PulseOffice.Documents.Fields.MailMergeSource? source)
    {
        element.SetAttributeValue(Text + "table-name", source?.Command ?? string.Empty);
        element.SetAttributeValue(Text + "table-type", _commandTypes.Token(source?.Type ?? PulseOffice.Documents.Fields.MergeCommandType.Table));
        element.SetAttributeValue(Text + "database-name", source?.Database ?? string.Empty);
    }

    private void ReadDatabase(XElement element, TextDocument document)
    {
        if (document.MergeSource is not null) return;
        var table = (string?)element.Attribute(Text + "table-name");
        var database = (string?)element.Attribute(Text + "database-name");
        if (string.IsNullOrEmpty(table) && string.IsNullOrEmpty(database)) return;
        document.MergeSource = new PulseOffice.Documents.Fields.MailMergeSource(database ?? string.Empty, table ?? string.Empty, _commandTypes.Value((string?)element.Attribute(Text + "table-type")));
    }

    private IEnumerable<string> SequenceReferences(TextDocument document) =>
        Paragraphs(document).SelectMany(paragraph => paragraph.Content.Runs)
            .Where(run => run.Field == TextFieldKind.Sequence && run.FieldDetail?.Format is { Length: > 0 })
            .Select(run => run.FieldDetail!.Format!);

    private bool HasBookmark(TextDocument document, string name) =>
        Paragraphs(document).Any(paragraph => paragraph.Marks.Any(mark => mark is PulseOffice.Documents.Marks.BookmarkMark bookmark && bookmark.Name == name));

    private IEnumerable<PulseOffice.Documents.Blocks.ParagraphBlock> Paragraphs(TextDocument document)
    {
        IEnumerable<PulseOffice.Documents.Blocks.ParagraphBlock> Walk(PulseOffice.Documents.Blocks.BlockContainer container) => container.Blocks.SelectMany(block => block switch
        {
            PulseOffice.Documents.Blocks.ParagraphBlock paragraph => [paragraph],
            PulseOffice.Documents.Blocks.SectionBlock section => Walk(section.Content),
            PulseOffice.Documents.Blocks.TableBlock table => table.Rows.SelectMany(row => row.Cells).SelectMany(cell => Walk(cell.Content)),
            _ => [],
        });
        return Walk(document.Body)
            .Concat(document.Notes.All.SelectMany(note => Walk(note.Content)))
            .Concat(document.Objects.All.SelectMany(item => item.Content.Stories).SelectMany(story => Walk(story)));
    }

    private void Detail(XElement element, TextRun run, string shown, OdtWriteSession session)
    {
        var document = session.Document;
        var detail = run.FieldDetail;
        switch (run.Field)
        {
            case TextFieldKind.Bookmark or TextFieldKind.Reference or TextFieldKind.NoteReference:
                element.SetAttributeValue(Text + "reference-format", detail?.Format ?? "text");
                if (run.Field == TextFieldKind.NoteReference && run.FieldArgument is { } id && document.Notes.Find(id)?.Kind == PulseOffice.Documents.Annotations.NoteKind.Endnote)
                    element.SetAttributeValue(Text + "note-class", "endnote");
                break;
            case TextFieldKind.VariableSet:
                element.SetAttributeValue(Office + "string-value", detail?.Format ?? shown);
                if (detail?.WhenFalse == PulseOffice.Documents.Fields.FieldVisibility.Invisible) element.SetAttributeValue(Text + "display", "none");
                break;
            case TextFieldKind.ConditionalText:
                element.SetAttributeValue(Text + "string-value-if-true", detail?.WhenTrue ?? string.Empty);
                element.SetAttributeValue(Text + "string-value-if-false", detail?.WhenFalse ?? string.Empty);
                element.SetAttributeValue(Text + "current-value", shown == (detail?.WhenTrue ?? string.Empty) ? "true" : "false");
                break;
            case TextFieldKind.Sequence:
                if (detail?.Value is { Length: > 0 } numbering) element.SetAttributeValue(Style + "num-format", numbering);
                if (detail?.RestartLevel is { } restart) element.SetAttributeValue(Pt + "restart-level", restart.ToString(CultureInfo.InvariantCulture));
                break;
            case TextFieldKind.HiddenParagraph:
                element.SetAttributeValue(Text + "is-hidden", run.Hidden == true ? "true" : "false");
                break;
            case TextFieldKind.Database:
                if (detail?.WhenTrue is { Length: > 0 } before) element.SetAttributeValue(Pt + "text-before", before);
                if (detail?.WhenFalse is { Length: > 0 } after) element.SetAttributeValue(Pt + "text-after", after);
                if (detail?.Format is { Length: > 0 } casing) element.SetAttributeValue(Pt + "case", casing);
                if (detail?.Value is { Length: > 0 } picture) element.SetAttributeValue(Pt + "number-picture", picture);
                if (detail?.DatePicture is { Length: > 0 } dated) element.SetAttributeValue(Pt + "date-picture", dated);
                break;
            case TextFieldKind.HiddenText:
                element.SetAttributeValue(Text + "string-value", detail?.WhenTrue ?? shown);
                element.SetAttributeValue(Text + "is-hidden", run.Hidden == true ? "true" : "false");
                break;
            default:
                if (detail?.Fixed == true) element.SetAttributeValue(Text + "fixed", "true");
                if (run.Field == TextFieldKind.Chapter && detail?.Value is { Length: > 0 } chapterLevel) element.SetAttributeValue(Text + "outline-level", chapterLevel);
                if (run.Field is TextFieldKind.PageNumber or TextFieldKind.SectionNumber or TextFieldKind.SectionPageCount && detail?.Value is { Length: > 0 } pageShape) element.SetAttributeValue(Style + "num-format", pageShape);
                if (detail?.Value is { Length: > 0 } stored && run.Field is TextFieldKind.Date or TextFieldKind.Time)
                    element.SetAttributeValue(Text + (run.Field == TextFieldKind.Date ? "date-value" : "time-value"), stored);
                if (detail?.Format is { Length: > 0 } format)
                {
                    element.SetAttributeValue(Pt + "format", format);
                    if (run.Field is TextFieldKind.Date or TextFieldKind.Time or TextFieldKind.CreatedDate or TextFieldKind.ModifiedDate
                        && DataStyle(session, format, run.Field == TextFieldKind.Time) is { } data)
                        element.SetAttributeValue(Style + "data-style-name", data);
                }
                break;
        }
    }

    private string? DataStyle(OdtWriteSession session, string picture, bool time)
    {
        if (session.FieldDataStyles.TryGetValue((picture, time), out var known)) return known;
        var name = "PtF" + (session.FieldDataStyleElements.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var style = dates.DataStyle(picture, name, time, session.Document.Language);
        if (style is not null) session.FieldDataStyleElements.Add(style);
        return session.FieldDataStyles[(picture, time)] = style is null ? null : name;
    }

    private XElement Citation(TextRun run, string shown, TextDocument document)
    {
        var identifier = run.FieldArgument ?? shown;
        var source = document.Bibliography.Find(identifier);
        var element = new XElement(Text + "bibliography-mark",
            new XAttribute(Text + "identifier", identifier),
            new XAttribute(Text + "bibliography-type", source?.Type ?? "book"));
        if (source is not null)
            foreach (var (field, value) in source.Values.Where(pair => pair.Value.Length > 0)) element.SetAttributeValue(Text + field, value);
        AddShown(element, shown);
        return element;
    }

    private readonly IReadOnlySet<string> _senderParts = new HashSet<string>(StringComparer.Ordinal)
    {
        "firstname", "lastname", "initials", "title", "position", "email", "phone-private", "fax", "company", "phone-work",
        "street", "city", "postal-code", "country", "state-or-province",
    };

    public bool Preserves(XElement element) => preserved.Preserves(element);

    private XElement Sender(TextRun run, string shown)
    {
        var part = run.FieldArgument is { } argument && _senderParts.Contains(argument) ? argument : "lastname";
        var element = new XElement(Text + ("sender-" + part));
        if (run.FieldDetail?.Fixed == true) element.SetAttributeValue(Text + "fixed", "true");
        AddShown(element, shown);
        return element;
    }

    public string Shown(XElement element) => text.Line(element);

    private void AddShown(XElement element, string shown) => element.Add(text.Paragraph(shown).Nodes());

    public OdtFieldRead? Read(XElement element, TextDocument document, OdtAutomaticStyles? data = null)
    {
        if (preserved.Read(element) is { } kept) return kept;
        if (element.Name == Text + "bibliography-mark") return ReadCitation(element, document);
        if (element.Name.Namespace == Text && element.Name.LocalName.StartsWith("sender-", StringComparison.Ordinal) && _senderParts.Contains(element.Name.LocalName["sender-".Length..]))
            return new OdtFieldRead(TextFieldKind.Sender, element.Name.LocalName["sender-".Length..], (string?)element.Attribute(Text + "fixed") == "true" ? new FieldDetail { Fixed = true } : null);
        var marker = (string?)element.Attribute(Pt + "field");
        var entry = _entries.FirstOrDefault(e => e.Element == element.Name && (marker is null
            ? !e.Fixed.Any(attribute => attribute.Name == Pt + "field")
            : e.Fixed.Any(attribute => attribute.Name == Pt + "field" && attribute.Value == marker)));
        var kind = entry?.Kind ?? _aliases.Where(alias => alias.Element == element.Name).Select(alias => (TextFieldKind?)alias.Kind).FirstOrDefault();
        if (kind is null) return null;
        var argumentName = entry?.Argument ?? (kind is TextFieldKind.Variable ? Text + "name" : kind is TextFieldKind.Bookmark ? Text + "ref-name" : null);
        var argument = (string?)element.Attribute(Pt + "argument") ?? (argumentName is null ? null : (string?)element.Attribute(argumentName));
        if (kind == TextFieldKind.Chapter && (string?)element.Attribute(Pt + "argument") is null && argument == "name") argument = null;
        if (Conditioned(kind.Value) && argument is not null) argument = Unprefixed(argument);
        if (kind == TextFieldKind.MergeNextIf && (string.IsNullOrWhiteSpace(argument) || argument.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)))
        {
            kind = TextFieldKind.MergeNext;
            argument = null;
        }
        if (kind is TextFieldKind.Database or TextFieldKind.MergeNext or TextFieldKind.MergeNextIf or TextFieldKind.MergeRecord) ReadDatabase(element, document);
        return new OdtFieldRead(kind.Value, argument, ReadDetail(element, kind.Value, data));
    }

    private string? Shape(string? format) =>
        format is not null && format != PulseOffice.Documents.Fields.SequenceFormats.Arabic && PulseOffice.Documents.Fields.SequenceFormats.All.Contains(format) ? format : null;

    private string? PageShape(string? format) =>
        format == PulseOffice.Documents.Fields.SequenceFormats.Arabic ? format : Shape(format);

    private string? ChapterLevel(string? level) =>
        int.TryParse(level, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value)
        && value is > 1 and <= PulseOffice.Documents.Fields.ChapterLevels.Deepest
            ? value.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;

    private string Unprefixed(string condition)
    {
        foreach (var prefix in new[] { "ooow:", "ooo:", "oooc:" })
            if (condition.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return condition[prefix.Length..];
        return condition;
    }

    private FieldDetail? ReadDetail(XElement element, TextFieldKind kind, OdtAutomaticStyles? data)
    {
        switch (kind)
        {
            case TextFieldKind.Bookmark or TextFieldKind.Reference or TextFieldKind.NoteReference:
                var format = (string?)element.Attribute(Text + "reference-format");
                if (element.Name == Text + "sequence-ref" && format is null) format = "category-and-value";
                return format is null or "text" || !_referenceFormats.Contains(format) ? null : new FieldDetail { Format = format };
            case TextFieldKind.VariableSet:
                return new FieldDetail
                {
                    Format = (string?)element.Attribute(Office + "string-value") ?? (string?)element.Attribute(Office + "value") ?? Shown(element),
                    WhenFalse = (string?)element.Attribute(Text + "display") == "none" ? PulseOffice.Documents.Fields.FieldVisibility.Invisible : null,
                };
            case TextFieldKind.ConditionalText:
                return new FieldDetail
                {
                    WhenTrue = (string?)element.Attribute(Text + "string-value-if-true") ?? string.Empty,
                    WhenFalse = (string?)element.Attribute(Text + "string-value-if-false") ?? string.Empty,
                };
            case TextFieldKind.Database:
                var before = (string?)element.Attribute(Pt + "text-before");
                var after = (string?)element.Attribute(Pt + "text-after");
                var casing = (string?)element.Attribute(Pt + "case") is { } token && PulseOffice.Documents.Fields.MergeCases.All.Contains(token) ? token : null;
                var picture = (string?)element.Attribute(Pt + "number-picture") is { Length: > 0 } kept ? kept : null;
                var datePicture = (string?)element.Attribute(Pt + "date-picture") is { Length: > 0 } date ? date : null;
                return before is null && after is null && casing is null && picture is null && datePicture is null
                    ? null
                    : new FieldDetail { WhenTrue = before, WhenFalse = after, Format = casing, Value = picture, DatePicture = datePicture };
            case TextFieldKind.HiddenText:
                return new FieldDetail { WhenTrue = (string?)element.Attribute(Text + "string-value") ?? Shown(element) };
            case TextFieldKind.Sequence:
                var named = (string?)element.Attribute(Text + "ref-name") is { Length: > 0 } reference ? reference : null;
                var numbering = Shape((string?)element.Attribute(Style + "num-format"));
                int? restart = int.TryParse((string?)element.Attribute(Pt + "restart-level"), NumberStyles.None, CultureInfo.InvariantCulture, out var restartLevel)
                    && restartLevel is >= 1 and <= PulseOffice.Documents.Fields.ChapterLevels.Deepest ? restartLevel : null;
                return named is null && numbering is null && restart is null ? null : new FieldDetail { Format = named, Value = numbering, RestartLevel = restart };
            default:
                var fixedValue = (string?)element.Attribute(Text + "fixed") == "true";
                var own = (string?)element.Attribute(Pt + "format")
                    ?? (kind is TextFieldKind.Date or TextFieldKind.Time or TextFieldKind.CreatedDate or TextFieldKind.ModifiedDate
                        ? dates.Picture(data?.Find(OdtAutomaticStyles.DataFamily, (string?)element.Attribute(Style + "data-style-name")))
                        : null);
                var stored = fixedValue ? (string?)element.Attribute(Text + "date-value") ?? (string?)element.Attribute(Text + "time-value") : null;
                if (kind is TextFieldKind.PageNumber or TextFieldKind.SectionNumber or TextFieldKind.SectionPageCount) stored = PageShape((string?)element.Attribute(Style + "num-format"));
                if (kind == TextFieldKind.Chapter) stored = ChapterLevel((string?)element.Attribute(Text + "outline-level"));
                return fixedValue || own is not null || stored is not null ? new FieldDetail { Fixed = fixedValue, Format = own, Value = stored } : null;
        }
    }

    private OdtFieldRead ReadCitation(XElement element, TextDocument document)
    {
        var identifier = ((string?)element.Attribute(Text + "identifier") ?? Shown(element)).Trim();
        if (identifier.StartsWith("CITATION ", StringComparison.OrdinalIgnoreCase)) identifier = identifier["CITATION ".Length..].Trim().Trim('"');
        var values = element.Attributes()
            .Where(attribute => attribute.Name.Namespace == Text && attribute.Name.LocalName is not ("identifier" or "bibliography-type"))
            .ToDictionary(attribute => attribute.Name.LocalName, attribute => attribute.Value, StringComparer.Ordinal);
        if (document.Bibliography.Find(identifier) is null)
            document.Bibliography.Store(new PulseOffice.Documents.Fields.BibliographySource(identifier, (string?)element.Attribute(Text + "bibliography-type") ?? "book", values));
        return new OdtFieldRead(TextFieldKind.Citation, identifier, null);
    }
}

internal sealed class OdtNumberFormats
{
    private readonly TokenMap<NumberFormat> _formats = new(NumberFormat.Arabic, "1",
        (NumberFormat.Arabic, "1"), (NumberFormat.LowerLetter, "a"), (NumberFormat.UpperLetter, "A"),
        (NumberFormat.LowerRoman, "i"), (NumberFormat.UpperRoman, "I"), (NumberFormat.None, ""),
        (NumberFormat.DecimalZero, "01, 02, 03, ..."), (NumberFormat.Ordinal, "1st"), (NumberFormat.OrdinalText, "First"),
        (NumberFormat.CardinalText, "One"), (NumberFormat.Hebrew, "א, ב, ג, ..."), (NumberFormat.ArabicAbjad, "أ, ب, ج, ..."),
        (NumberFormat.ArabicAlpha, "أ, ب, ت, ..."), (NumberFormat.Hiragana, "あ, い, う, ..."), (NumberFormat.Katakana, "ア, イ, ウ, ..."),
        (NumberFormat.KatakanaIroha, "イ, ロ, ハ, ..."), (NumberFormat.ChineseCounting, "一, 二, 三, ..."),
        (NumberFormat.ThaiLetters, "ก, ข, ฃ, ..."), (NumberFormat.RussianLower, "а, б, в, ..."), (NumberFormat.RussianUpper, "А, Б, В, ..."));

    private readonly TokenMap<NumberFormat> _extensions = new(NumberFormat.Arabic, "arabic",
        (NumberFormat.DecimalZero, "decimal-zero"), (NumberFormat.Ordinal, "ordinal"), (NumberFormat.OrdinalText, "ordinal-text"),
        (NumberFormat.CardinalText, "cardinal-text"), (NumberFormat.Hebrew, "hebrew"), (NumberFormat.ArabicAbjad, "arabic-abjad"),
        (NumberFormat.ArabicAlpha, "arabic-alpha"), (NumberFormat.Hiragana, "hiragana"), (NumberFormat.Katakana, "katakana"),
        (NumberFormat.KatakanaIroha, "katakana-iroha"), (NumberFormat.IdeographDigital, "ideograph-digital"),
        (NumberFormat.ChineseCounting, "chinese-counting"), (NumberFormat.ThaiLetters, "thai-letters"),
        (NumberFormat.RussianLower, "russian-lower"), (NumberFormat.RussianUpper, "russian-upper"));

    public string Token(NumberFormat format) => _formats.Token(format);

    public string? Extension(NumberFormat format) => _extensions.Find(_extensions.Token(format)) == format ? _extensions.Token(format) : null;

    public NumberFormat Value(string? token) => token is null ? NumberFormat.Arabic : _formats.Value(token);

    public NumberFormat Value(string? token, string? extension) => _extensions.Find(extension) ?? Value(token);

    public bool Knows(string? token) => token is null || _formats.Find(token) is not null;

    public bool Knows(string? token, string? extension) => _extensions.Find(extension) is not null || Knows(token);
}

internal sealed class OdtVocabulary
{
    public TokenMap<ParagraphStyleCategory> Categories { get; } = new(ParagraphStyleCategory.Text, "text",
        (ParagraphStyleCategory.Text, "text"), (ParagraphStyleCategory.Chapter, "chapter"), (ParagraphStyleCategory.List, "list"),
        (ParagraphStyleCategory.Index, "index"), (ParagraphStyleCategory.Special, "extra"));

    public TokenMap<PageUsage> Usage { get; } = new(PageUsage.All, "all",
        (PageUsage.All, "all"), (PageUsage.Left, "left"), (PageUsage.Right, "right"), (PageUsage.Mirrored, "mirrored"));

    public TokenMap<NoteNumbering> Restart { get; } = new(NoteNumbering.Document, "document",
        (NoteNumbering.Document, "document"), (NoteNumbering.Chapter, "chapter"), (NoteNumbering.Page, "page"));

    public TokenMap<NoteKind> NoteClass { get; } = new(NoteKind.Footnote, "footnote",
        (NoteKind.Footnote, "footnote"), (NoteKind.Endnote, "endnote"));

    public TokenMap<PulseOffice.Documents.Blocks.CellVerticalAlign> VerticalAlign { get; } = new(PulseOffice.Documents.Blocks.CellVerticalAlign.Top, "top",
        (PulseOffice.Documents.Blocks.CellVerticalAlign.Top, "top"), (PulseOffice.Documents.Blocks.CellVerticalAlign.Middle, "middle"),
        (PulseOffice.Documents.Blocks.CellVerticalAlign.Bottom, "bottom"));
}
