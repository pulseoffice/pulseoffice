using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Editing.Tables;
using PulseOffice.Document.Tables;
using System.Globalization;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.UI.Editing;

public enum CharacterToggle { Bold, Italic, Underline }

public sealed class FolioEditor : IDisposable
{
    private readonly FolioEditingServices _services;
    private readonly PendingCharacterFormat _pending = new();
    private readonly IDocumentLayoutEngine _engine;
    private readonly IPositionTracker _tracker;
    private readonly TrackedPosition _anchor;
    private readonly TrackedPosition _caret;
    private DocumentLayout? _layout;
    private DocumentLayout? _live;
    private int? _preeditCursor;
    private DocumentPosition _liveAt;
    private double? _preferredX;
    private bool _pastControlEnd;
    private bool _beforeObject;
    private bool _dirty;
    private bool _unsettled;

    public FolioEditor(TextDocument document, UndoStack history, FolioEditingServices services, Func<bool> readOnly)
        : this(document, services.Engines(), null, history, services, readOnly)
    {
        services.Assist.Learn(document);
    }

    public FolioEditor(FolioPreparation prepared, UndoStack history, FolioEditingServices services, Func<bool> readOnly)
        : this(prepared.Document, prepared.Engine, prepared.Layout, history, services, readOnly)
    {
        Progressive = prepared.Pending;
    }

    private FolioEditor(TextDocument document, IDocumentLayoutEngine engine, DocumentLayout? layout, UndoStack history, FolioEditingServices services, Func<bool> readOnly)
    {
        Document = document;
        History = history;
        _services = services;
        ReadOnly = readOnly;
        _engine = engine;
        _layout = layout;
        _unsettled = layout is not null;
        _tracker = services.Trackers.Create(document);
        var first = new DocumentPosition(services.Order.StoryOf(document, FirstBodyParagraph().Id)[0].Id, 0);
        _anchor = _tracker.Track(first);
        _caret = _tracker.Track(first);
        document.Changed += OnDocumentChanged;
        MoveDisplay = new FolioMoveDisplayLink(this, services.Moves);
        Cells = new FolioCellCursor(this);
        Objects = new FolioSelectedObject(this);
        Brush = new FolioFormatBrush(this);
        Gate = new FolioEditGate(this, services);
    }

    public TextDocument Document { get; }

    public FolioMoveDisplayLink MoveDisplay { get; }

    public FolioCellCursor Cells { get; }

    public FolioSelectedObject Objects { get; }

    public FolioFormatBrush Brush { get; }

    public FolioVisitedLinks VisitedLinks { get; } = new();

    public UndoStack History { get; }

    public Func<bool> ReadOnly { get; }

    public event EventHandler? Changed;

    public DocumentPosition Anchor => _anchor.Position;

    public DocumentPosition Caret => _caret.Position;

    public bool HasSelection => Anchor != Caret;

    public bool CaretBeforeObject => _beforeObject && !HasSelection && _services.ObjectStops.At(Document, Caret).Count > 0;

    public DocumentRange Selection =>
        _services.Order.Compare(Document, Anchor, Caret) <= 0 ? new DocumentRange(Anchor, Caret) : new DocumentRange(Caret, Anchor);

    public DocumentLayout Layout
    {
        get
        {
            var stale = _layout is null || _dirty || _unsettled;
            _layout = _layout is null ? _engine.Layout(Document) : _dirty ? _engine.Relayout(Document, _layout) : _layout;
            _dirty = false;
            _unsettled = false;
            if (stale && !ReadOnly())
            {
                _services.ShapeSizes.Settle(Document, _layout);
                if (_services.Connectors.Settle(Document, _layout)) _layout = _engine.Relayout(Document, _layout);
            }
            return _layout;
        }
    }

    public string? Preedit { get; private set; }

    public DocumentPosition PreeditAt => Selection.Start;

    public DocumentLayout DisplayLayout
    {
        get
        {
            if (Preedit is not { } preedit) return Layout;
            var committed = Layout;
            if (_live is null || _liveAt != PreeditAt)
            {
                _liveAt = PreeditAt;
                _live = _services.Preedit.Compose(_engine, Document, committed, PreeditAt, preedit);
            }
            return _live;
        }
    }

    public DocumentPosition DisplayCaret =>
        Preedit is { } preedit ? PreeditAt with { Offset = PreeditAt.Offset + Math.Clamp(_preeditCursor ?? preedit.Length, 0, preedit.Length) } : Caret;

    public void SetPreedit(string? text, int? cursor)
    {
        var next = string.IsNullOrEmpty(text) || ReadOnly() ? null : text;
        if (next == Preedit && cursor == _preeditCursor) return;
        Preedit = next;
        _preeditCursor = cursor;
        _live = null;
        PreeditChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? PreeditChanged;

    public string? TextOf(string paragraphId)
    {
        try
        {
            return Paragraph(paragraphId).Text;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    public PulseOffice.Text.Rich.TextParagraph? ContentOf(string paragraphId)
    {
        try
        {
            return Paragraph(paragraphId).Content;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    public DocumentLayout? CurrentLayout => _layout;

    public void Dispose()
    {
        Document.Changed -= OnDocumentChanged;
        MoveDisplay.Unlink();
        _tracker.Dispose();
    }

    public string? SelectedObjectId { get => _picks.Primary; private set => _picks.Only(value); }

    private readonly FolioObjectPicks _picks = new();

    public IReadOnlyList<string> SelectedObjectIds => _picks.All;

    public void ToggleObject(string objectId)
    {
        if (Document.Objects.Find(objectId) is null) return;
        if (SelectedObjectId is null)
        {
            SelectObject(objectId);
            return;
        }
        _picks.Toggle(objectId);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SelectObject(string? objectId)
    {
        var next = objectId is not null && Document.Objects.Find(objectId) is not null ? objectId : null;
        if (_picks.IsOnly(next)) return;
        SelectedObjectId = next;
        if (next is not null)
        {
            LeaveObjectStory(next);
            _anchor.Position = _caret.Position;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void LeaveObjectStory(string objectId)
    {
        if (!_services.Order.Contains(Document, _caret.Position.ParagraphId)) return;
        var story = _services.Stories.Find(Document, _caret.Position.ParagraphId).Story;
        if (!Document.Objects.All.Any(item => ReferenceEquals(item.Content.Story, story))) return;
        var paragraph = Document.Objects.Find(objectId)?.Anchor switch
        {
            PulseOffice.Documents.Objects.ParagraphAnchor anchor => anchor.ParagraphId,
            PulseOffice.Documents.Objects.CharacterAnchor anchor => anchor.ParagraphId,
            PulseOffice.Documents.Objects.AsCharacterAnchor anchor => anchor.ParagraphId,
            _ => null,
        };
        _caret.Position = paragraph is not null && _services.Order.Contains(Document, paragraph)
            ? new DocumentPosition(paragraph, 0)
            : new DocumentPosition(FirstBodyParagraph().Id, 0);
    }

    public void Refresh() => Changed?.Invoke(this, EventArgs.Empty);

    public void Reflow()
    {
        _engine.Invalidate();
        _layout = null;
        _live = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<DocumentRange> BlockRanges { get; private set; } = [];

    public void SelectBlock(IReadOnlyList<DocumentRange> ranges)
    {
        if (ranges.Count == 0) return;
        Select(ranges[0].Start, ranges[^1].End);
        BlockRanges = ranges;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Select(DocumentPosition anchor, DocumentPosition caret, PulseOffice.Documents.Layout.Queries.LayoutText? layoutText = null)
    {
        BlockRanges = [];
        SelectedObjectId = null;
        LayoutText = layoutText;
        _anchor.Position = Clamp(anchor);
        _caret.Position = Clamp(caret);
        _preferredX = null;
        _pastControlEnd = _beforeObject = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public PulseOffice.Documents.Layout.Queries.LayoutText? LayoutText { get; private set; }

    public IReadOnlyList<PulseOffice.Documents.Layout.Queries.LayoutText> LayoutTexts => _services.Notices.Of(this);

    public void SelectLayoutText(PulseOffice.Documents.Layout.Queries.LayoutText text) => Select(Caret, Caret, text);

    public void PlaceCaret(DocumentPosition position, bool extend) => Select(extend ? Anchor : position, position);

    public void SelectWord(DocumentPosition position)
    {
        var text = Paragraph(position.ParagraphId).Text;
        var (start, end) = _services.Words.Enclosing(text, position.Offset);
        Select(position with { Offset = start }, position with { Offset = end });
    }

    public void SelectParagraph(DocumentPosition position) =>
        Select(position with { Offset = 0 }, position with { Offset = Paragraph(position.ParagraphId).Length });

    public void SelectAll()
    {
        var story = _services.Order.StoryOf(Document, Caret.ParagraphId);
        Select(new DocumentPosition(story[0].Id, 0), new DocumentPosition(story[^1].Id, story[^1].Length));
    }

    public void Move(CaretMotion motion, bool extend, int pageLines = 20)
    {
        BlockRanges = [];
        if (!extend && HasSelection && motion is CaretMotion.Left or CaretMotion.Right)
        {
            var edge = motion == CaretMotion.Left ? Selection.Start : Selection.End;
            Select(edge, edge);
            return;
        }
        if (!extend && !HasSelection && _services.ObjectStops.Step(Document, Caret, CaretBeforeObject, motion) is { } stop)
        {
            _beforeObject = stop;
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }
        var from = Caret;
        var target = _services.Navigator.Move(Document, Layout, Caret, motion, _preferredX, pageLines);
        _beforeObject = !extend && _services.ObjectStops.Lands(Document, from, target.Position, motion);
        _anchor.Position = extend ? Anchor : target.Position;
        _caret.Position = target.Position;
        _preferredX = target.PreferredX;
        _pastControlEnd = !extend && (motion is CaretMotion.DocumentEnd or CaretMotion.LineEnd || motion == CaretMotion.Right && from == target.Position) && ControlAt(Caret) is { } span && span.End == Caret;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public FolioEditGate Gate { get; }

    public bool Locked() => Gate.Locked();

    public event EventHandler<PulseOffice.Documents.Protection.EditVerdict>? Refused
    {
        add => Gate.Refused += value;
        remove => Gate.Refused -= value;
    }

    public bool RefusesEdit() => Gate.RefusesEdit();

    public bool RefusesEdit(string paragraphId) => Gate.RefusesEdit(paragraphId);

    public bool DocumentLocked() => Gate.DocumentLocked();

    public bool RefusesEdit(DocumentRange range) => RefusesEdit() || RefusesRange(range);

    public bool RefusesRange(DocumentRange range) => Gate.RefusesRange(range);

    public bool RefusesDocumentEdit() => Gate.RefusesDocumentEdit();

    public PulseOffice.Documents.Protection.EditVerdict Verdict() => Gate.Verdict();

    public bool Type(string text) =>
        Insert(text, () => History.BeginTransaction("typing", TypingRun.Of(HasSelection ? Selection.Start : Caret, text)), assisted: true);

    public bool Type(string text, CharacterProperties properties) =>
        Insert(text, () => History.BeginTransaction("typing"), assisted: false, properties);

    public bool PasteText(string text) =>
        Insert(text.ReplaceLineEndings("\n"), () => History.BeginTransaction("paste-unformatted"), assisted: false);

    private bool Insert(string text, Func<IDisposable> transaction, bool assisted, CharacterProperties? forced = null)
    {
        SetPreedit(null, null);
        if (Gate.RefusesFilling() || text.Length == 0) return false;
        if (!HasSelection && _pastControlEnd && Beside(text)) return true;
        if (FillPlaceholder(text)) return true;
        if (!HasSelection && !Typable(Caret, text)) return !_services.Controls.Forms.Restricts(Document) && Beside(text);
        var taken = HasSelection ? null : _pending.Take(Caret);
        var pending = forced is null ? taken : taken is null ? forced : forced.Over(taken);
        var before = CaretBeforeObject && !text.Contains('\n');
        using (transaction())
        {
            DeleteSelection();
            var start = Caret;
            _services.Editor.InsertText(Document, History, start, text);
            if (before) _services.ObjectStops.Follow(Document, History, start, start with { Offset = start.Offset + text.Length });
            if (pending is not null && !text.Contains('\n') && !text.Contains('\r'))
                _services.Editor.SetCharacter(Document, History, new DocumentRange(start, start with { Offset = start.Offset + text.Length }), pending);
            Recalculate();
        }
        _beforeObject = before;
        Collapse();
        if (!assisted) return true;
        if (text.Length == 1 && _services.Boundary.IsBoundary(text[0])) Correct();
        _services.Assist.AfterTyping(this, text);
        return true;
    }

    public PulseOffice.Documents.Controls.ContentControlSpan? ControlAt(DocumentPosition position) => _services.Controls.Catalog.At(Document, position);

    private bool Typable(DocumentPosition at, string text)
    {
        if (_services.Controls.Guard.LocksTyping(Document, at)) return false;
        if (ControlAt(at) is not { } span) return true;
        var breaks = text.Contains('\u2028') || text.Contains('\n') || text.Contains('\r');
        return !breaks || span.Control.Kind == PulseOffice.Documents.Controls.ContentControlKind.RichText
            || span.Control is { Kind: PulseOffice.Documents.Controls.ContentControlKind.PlainText, MultiLine: true };
    }

    private bool Beside(string text)
    {
        if (ControlAt(Caret) is not { } span || !span.InOneParagraph || Caret != span.Start && Caret != span.End) return false;
        var outer = Caret == span.End ? span.End : span.Start;
        _services.Controls.Editing.InsertBeside(Document, History, span.Id, outer, text);
        var after = outer with { Offset = outer.Offset + text.Length };
        Select(after, after);
        return true;
    }

    private bool FillPlaceholder(string text)
    {
        var at = HasSelection ? Selection.Start : Caret;
        if (ControlAt(at) is not { Control.ShowingPlaceholder: true } span || !_services.Controls.Guard.AcceptsTyping(span.Control) || !span.InOneParagraph) return false;
        if (HasSelection && (Selection.Start.Offset < span.Start.Offset || Selection.End.ParagraphId != span.End.ParagraphId || Selection.End.Offset > span.End.Offset)) return false;
        var value = text.Replace('\n', '\u2028');
        _services.Controls.Editing.Fill(Document, History, span.Id, value);
        var end = new DocumentPosition(span.Start.ParagraphId, span.Start.Offset + value.Length);
        Select(end, end);
        return true;
    }

    private void Refill() =>
        _services.Controls.Editing.Refill(Document, History, _services.Controls.Placeholders.For(PulseOffice.Documents.Controls.ContentControlKind.RichText));

    public bool Backspace()
    {
        if (Gate.RefusesFilling() || !HasSelection && Caret.Offset == 0 && Neighbour(Caret.ParagraphId, -1) is { } previous && Gate.Generated(previous.Id)) return false;
        if (_services.Assist.RemoveNumberAtItemStart(this)) return true;
        return Deleting(BackspaceCore);
    }

    private bool Deleting(Func<bool> core)
    {
        using (History.BeginTransaction("delete"))
        {
            if (!core()) return false;
            Recalculate();
            Refill();
            return true;
        }
    }

    private bool BackspaceCore()
    {
        if (HasSelection) return !Gate.RefusesShielded(Selection) && Erase();
        var caret = Caret;
        if (Paragraph(caret.ParagraphId).Marks.OfType<PulseOffice.Documents.Marks.NoteMark>().LastOrDefault(mark => mark.Offset == caret.Offset) is { } note)
            return !Gate.RefusesShielded(DocumentRange.At(caret)) && _services.Editor.RemoveNote(Document, History, note.NoteId) is not null;
        if (!CaretBeforeObject && Paragraph(caret.ParagraphId).Marks.OfType<PulseOffice.Documents.Marks.ObjectMark>().LastOrDefault(mark => mark.Offset == caret.Offset && Document.Objects.Find(mark.ObjectId)?.Anchor is PulseOffice.Documents.Objects.AsCharacterAnchor) is { } inline)
            return !Gate.RefusesShielded(DocumentRange.At(caret)) && _services.Editor.RemoveObject(Document, History, inline.ObjectId) is not null;
        if (caret.Offset > 0)
        {
            var text = Paragraph(caret.ParagraphId).Text;
            var from = _services.Clusters.Previous(text, caret.Offset);
            if (Gate.RefusesShielded(DocumentRange.In(caret.ParagraphId, from, caret.Offset))) return false;
            _services.Editor.Delete(Document, History, DocumentRange.In(caret.ParagraphId, from, caret.Offset));
            Collapse();
            return true;
        }
        if (Neighbour(caret.ParagraphId, -1) is not { } previous || Gate.FormRefuses(new DocumentRange(new DocumentPosition(previous.Id, previous.Length), caret))) return false;
        _services.Editor.Delete(Document, History, new DocumentRange(new DocumentPosition(previous.Id, previous.Length), caret));
        Collapse();
        return true;
    }

    public bool DeleteForward()
    {
        if (Gate.RefusesFilling() || !HasSelection && Caret.Offset >= Paragraph(Caret.ParagraphId).Length && Neighbour(Caret.ParagraphId, 1) is { } next && Gate.Generated(next.Id)) return false;
        return Deleting(DeleteForwardCore);
    }

    private bool DeleteForwardCore()
    {
        if (HasSelection) return !Gate.RefusesShielded(Selection) && Erase();
        var caret = Caret;
        if (CaretBeforeObject) return !Gate.RefusesShielded(DocumentRange.At(caret)) && _services.Editor.RemoveObject(Document, History, _services.ObjectStops.At(Document, caret)[0]) is not null;
        var text = Paragraph(caret.ParagraphId).Text;
        if (caret.Offset < text.Length)
        {
            var to = _services.Clusters.Next(text, caret.Offset);
            if (Gate.RefusesShielded(DocumentRange.In(caret.ParagraphId, caret.Offset, to))) return false;
            _services.Editor.Delete(Document, History, DocumentRange.In(caret.ParagraphId, caret.Offset, to));
            Collapse();
            return true;
        }
        if (Neighbour(caret.ParagraphId, 1) is not { } next || Gate.FormRefuses(new DocumentRange(caret, new DocumentPosition(next.Id, 0)))) return false;
        _services.Editor.Delete(Document, History, new DocumentRange(caret, new DocumentPosition(next.Id, 0)));
        Collapse();
        return true;
    }

    public bool SplitParagraph()
    {
        if (Gate.RefusesFilling()) return false;
        if (!HasSelection && !_pastControlEnd && ControlAt(Caret) is { } inside && inside.Control.Kind != PulseOffice.Documents.Controls.ContentControlKind.RichText)
            return inside.Control is { Kind: PulseOffice.Documents.Controls.ContentControlKind.PlainText, MultiLine: true } && Type("\u2028");
        if (_services.Controls.Forms.Restricts(Document)) return false;
        if (_services.Assist.AcceptCompletion(this) || _services.Assist.EndEmptyListItem(this)) return true;
        (string? Style, CharacterProperties Format) carried;
        using (History.BeginTransaction("split-paragraph"))
        {
            DeleteSelection();
            var formatted = Caret.ParagraphId;
            var applied = _services.Assist.FormatBeforeSplit(this);
            carried = (CurrentParagraph().StyleName, DirectFormatAtCaret());
            var (before, at) = (CaretBeforeObject, Caret);
            _services.Editor.SplitParagraph(Document, History, Caret);
            if (before) _services.ObjectStops.Follow(Document, History, at, Caret);
            _services.Assist.SettleAfterSplit(this, applied, formatted);
        }
        Collapse();
        if (carried.Format != CharacterProperties.None && CurrentParagraph() is { Text.Length: 0 } next && next.StyleName == carried.Style) _pending.Merge(carried.Format, Caret);
        return true;
    }

    public bool LineBreak() => Type("\u2028");

    public bool Replace(DocumentRange range, string text)
    {
        if (ReadOnly() || _services.Guard.Check(Document, range.Start.ParagraphId) != PulseOffice.Documents.Protection.EditVerdict.Allowed || Shielded(range)) return false;
        var end = _tracker.Track(range.End);
        try
        {
            using (History.BeginTransaction("replace"))
            {
                if (text.Length > 0) _services.Editor.InsertText(Document, History, range.End, text);
                if (!range.IsCollapsed) _services.Editor.Delete(Document, History, range);
            }
            Select(end.Position, end.Position);
        }
        finally
        {
            _tracker.Release(end);
        }
        return true;
    }

    public string SelectedText()
    {
        if (BlockRanges.Count > 0)
            return string.Join('\n', BlockRanges.Select(range => Paragraph(range.Start.ParagraphId).Text[Math.Min(range.Start.Offset, Paragraph(range.Start.ParagraphId).Length)..Math.Min(range.End.Offset, Paragraph(range.Start.ParagraphId).Length)]));
        if (SelectedObjectId is not null || !HasSelection) return string.Empty;
        var range = Selection;
        var paragraphs = _services.Order.Between(Document, range.Start, range.End);
        return string.Join('\n', paragraphs.Select(paragraph =>
        {
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length;
            return paragraph.Text[Math.Min(from, paragraph.Length)..Math.Clamp(to, from, paragraph.Length)].Replace('\u2028', '\n');
        }));
    }

    public DocumentFragment? Copy() =>
        BlockRanges.Count > 0 ? BlockFragment()
        : SelectedObjectId is { } id ? _services.Objects.Of(Document, id) : HasSelection ? _services.Clipboard.Copy(Document, Selection) : null;

    private DocumentFragment BlockFragment() =>
        new(new PulseOffice.Documents.Blocks.BlockContainer(SelectedText().Split('\n').Select((line, index) => new PulseOffice.Documents.Blocks.ParagraphBlock("block" + index, line))),
            Document.Styles, [], [], []);

    public DocumentFragment? Cut()
    {
        if (RefusesEdit()) return null;
        if (SelectedObjectId is { } id)
        {
            var copied = _services.Objects.Of(Document, id);
            Objects.Delete();
            return copied;
        }
        if (BlockRanges.Count > 0)
        {
            var block = BlockFragment();
            using (History.BeginTransaction("cut"))
                DeleteSelection();
            Collapse();
            return block;
        }
        if (!HasSelection || Gate.RefusesShielded(Selection)) return null;
        var fragment = _services.Clipboard.Cut(Document, History, Selection);
        Collapse();
        return fragment;
    }

    public bool Paste(DocumentFragment fragment)
    {
        if (RefusesEdit() || fragment.IsEmpty) return false;
        SelectedObjectId = null;
        using (History.BeginTransaction("paste"))
        {
            DeleteSelection();
            _services.Clipboard.Paste(Document, History, Caret, fragment);
            Recalculate();
        }
        Collapse();
        return true;
    }

    public bool Toggle(CharacterToggle toggle)
    {
        var range = HasSelection ? Selection : WordAt(Caret);
        if (RefusesEdit(range)) return false;
        if (range.IsCollapsed)
        {
            _pending.Toggle(toggle, !IsOn(toggle), Caret);
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }
        var on = !IsOn(toggle, range);
        var properties = toggle switch
        {
            CharacterToggle.Bold => new CharacterProperties { Bold = on },
            CharacterToggle.Italic => new CharacterProperties { Italic = on },
            _ => new CharacterProperties { Underline = on },
        };
        _services.Editor.SetCharacter(Document, History, range, properties);
        return true;
    }

    public bool IsOn(CharacterToggle toggle) =>
        (HasSelection ? null : _pending.State(toggle, Caret)) ?? IsOn(toggle, HasSelection ? Selection : DocumentRange.At(Caret));

    public bool Format(CharacterProperties properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var range = CharacterRange();
        if (!range.IsCollapsed) return Apply((documents, target) => documents.SetCharacter(Document, History, target, properties), range);
        if (RefusesEdit(range)) return false;
        _pending.Merge(properties, Caret);
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public DocumentRange CharacterRange() => HasSelection ? Selection : WordAt(Caret);

    public DocumentRange ParagraphRange() => HasSelection ? Selection : DocumentRange.At(Caret);

    public FolioEditingServices Services => _services;

    public bool Apply(Action<IDocumentEditor, DocumentRange> change, DocumentRange range) => !RefusesEdit(range) && Done(() => change(_services.Editor, range));

    public bool Change(Action change) => !ReadOnly() && Done(change);

    private bool Done(Action change)
    {
        change();
        _dirty = true;
        _live = null;
        Normalize();
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public PulseOffice.Documents.UI.Editing.IFolioProgressiveLayout? Progressive { get; }

    public void Adopt(DocumentLayout layout)
    {
        _engine.Invalidate();
        (_layout, _unsettled, _live) = (layout, true, null);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Insert(Action<IDocumentEditor, DocumentPosition> change, string description) => Insert(change, description, null);

    public bool Insert(Action<IDocumentEditor, DocumentPosition> change, string description, PulseOffice.Document.Commands.IUndoMergeKey? mergeKey)
    {
        if (RefusesEdit()) return false;
        using (History.BeginTransaction(description, mergeKey))
        {
            DeleteSelection();
            change(_services.Editor, Caret);
        }
        Collapse();
        return true;
    }

    public void EnterNote(PulseOffice.Documents.Annotations.Note note)
    {
        if (note.Content.Blocks.OfType<ParagraphBlock>().LastOrDefault() is not { } paragraph) return;
        var end = new DocumentPosition(paragraph.Id, paragraph.Length);
        Select(end, end);
    }

    private readonly RunsAtCaret _runs = new();

    private CharacterProperties DirectFormatAtCaret()
    {
        var at = Clamp(Caret);
        var written = _services.Direct.Run(_runs.Before(Paragraph(at.ParagraphId).Content, at.Offset));
        return _pending.At(Caret) is { } pending ? pending.Over(written) : written;
    }

    public PulseOffice.Text.Rich.TextRun EffectiveRun()
    {
        var position = Clamp(HasSelection ? Selection.Start : Caret);
        var content = Paragraph(position.ParagraphId).Content;
        var effective = _services.Styles.EffectiveRun(Document.Styles, content, _runs.Before(content, HasSelection ? position.Offset + 1 : position.Offset));
        if (HasSelection || _pending.At(Caret) is not { } pending) return effective;
        return _services.Direct.Apply(effective, pending.Over(_services.Direct.Run(effective)));
    }

    public PulseOffice.Text.Rich.TextParagraph EffectiveParagraph() =>
        _services.Styles.EffectiveParagraph(Document.Styles, Paragraph(Clamp(Caret).ParagraphId).Content);

    public PulseOffice.Text.Rich.TextParagraph CurrentParagraph() => Paragraph(Clamp(Caret).ParagraphId).Content;

    public FolioTableServices Tables => _services.Tables;

    public TableSelection? TableAt() => _services.Tables.Selections.Select(Document, Anchor, Caret);

    public bool InTable => _services.Tables.Editing.Locate(Document, Caret.ParagraphId) is not null;

    public TableSelection? CellRange() => HasSelection && TableAt() is { Range.IsSingleCell: false } selection ? selection : null;

    public CultureInfo Culture() => _services.Cultures.For(EffectiveRun().Language, Document.Language);

    private void Recalculate()
    {
        if (_services.Tables.Editing.Locate(Document, Caret.ParagraphId) is not { } at) return;
        if (!at.Table.Rows.Any(row => row.Cells.Any(cell => cell.Formula is not null))) return;
        _services.Tables.Formulas.Recalculate(Document, History, at.Table, Culture());
    }

    public void Normalize()
    {
        _anchor.Position = Clamp(_anchor.Position);
        _caret.Position = Clamp(_caret.Position);
    }

    private bool IsOn(CharacterToggle toggle, DocumentRange range)
    {
        var runs = _services.EffectiveRuns(Document, range);
        return runs.Count > 0 && runs.All(run => toggle switch
        {
            CharacterToggle.Bold => run.Bold,
            CharacterToggle.Italic => run.Italic,
            _ => run.Underline,
        });
    }

    private DocumentRange WordAt(DocumentPosition position)
    {
        var (start, end) = _services.Words.Around(Paragraph(position.ParagraphId).Text, position.Offset);
        return DocumentRange.In(position.ParagraphId, start, end);
    }

    private void Correct()
    {
        if (!_services.AutoCorrect.Enabled) return;
        var caret = Caret;
        var text = Paragraph(caret.ParagraphId).Text;
        var before = text.Remove(caret.Offset - 1, 1);
        var options = _services.AutoCorrect.Options with { Language = Document.Language };
        if (_services.Boundary.AfterTyping(before, text, caret.Offset, options) is not { } correction) return;
        using (History.BeginTransaction("autocorrect"))
        {
            _services.Editor.Delete(Document, History, DocumentRange.In(caret.ParagraphId, correction.Start, correction.Start + correction.Length));
            _services.Editor.InsertText(Document, History, new DocumentPosition(caret.ParagraphId, correction.Start), correction.Replacement);
        }
        _caret.Position = new DocumentPosition(caret.ParagraphId, correction.Caret);
        Collapse();
    }

    private bool Erase()
    {
        DeleteSelection();
        Collapse();
        return true;
    }

    public bool Shielded(DocumentRange range) =>
        !range.IsCollapsed && (Gate.FormRefuses(range) || _services.Guard.Protects(Document, _services.Order.Between(Document, range.Start, range.End), range) || _services.Controls.Guard.Protects(Document, range));

    private void DeleteSelection()
    {
        if (BlockRanges.Count > 0)
        {
            var blocks = BlockRanges;
            BlockRanges = [];
            foreach (var piece in blocks.Reverse().Where(candidate => !candidate.IsCollapsed && !Shielded(candidate))) _services.Editor.Delete(Document, History, piece);
            _anchor.Position = blocks[0].Start;
            _caret.Position = blocks[0].Start;
            return;
        }
        if (!HasSelection) return;
        var range = Selection;
        if (Shielded(range))
        {
            _anchor.Position = range.End;
            _caret.Position = range.End;
            return;
        }
        var objects = _services.InlineObjects.CoveredBy(Document, range);
        _services.Editor.Delete(Document, History, range);
        foreach (var id in objects.Where(id => Document.Objects.Find(id) is not null)) _services.Editor.RemoveObject(Document, History, id);
        _anchor.Position = range.Start;
        _caret.Position = range.Start;
    }

    private void Collapse()
    {
        Normalize();
        _anchor.Position = _caret.Position;
        _preferredX = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private ParagraphBlock? Neighbour(string paragraphId, int direction)
    {
        var location = _services.Stories.Find(Document, paragraphId).Location;
        var index = location.Index + direction;
        return index >= 0 && index < location.Container.Count && location.Container[index] is ParagraphBlock paragraph ? paragraph : null;
    }

    private ParagraphBlock Paragraph(string id) => _services.Stories.Find(Document, id).Paragraph;

    private ParagraphBlock FirstBodyParagraph() =>
        Document.Body.Blocks.OfType<ParagraphBlock>().FirstOrDefault() ?? _services.Stories.Paragraphs(Document).First();

    private DocumentPosition Clamp(DocumentPosition position)
    {
        if (!_services.Order.Contains(Document, position.ParagraphId)) return new DocumentPosition(FirstBodyParagraph().Id, 0);
        var length = Paragraph(position.ParagraphId).Length;
        return position with { Offset = Math.Clamp(position.Offset, 0, length) };
    }

    private void OnDocumentChanged(object? sender, EventArgs e)
    {
        _picks.Keep(id => Document.Objects.Find(id) is not null);
        _dirty = true;
        _live = null;
        Normalize();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
