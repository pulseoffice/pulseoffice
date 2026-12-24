using PulseOffice.Document.Tables;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using System;
using System.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckModeViews(DeckViewState state, IDeckViewHost host, ISlideRenderer renderer, DeckMasterViews masters, DeckTextCorrection correction, PulseOffice.UI.Controls.Objects.IAnimatedImageProbe stillImages, IDeckOutlineText outlineText, IOutlineSlideMatching outlineMatching, IOutlineBlockMove outlineMove, IOutlineBlockTransfer outlineTransfer, DeckSectionHeaders sectionHeaders, SlideStripLayout stripLayout, IDeckPaneSizes sizes, PulseOffice.UI.Controls.Text.Editing.RichTextFieldServices notesServices, PulseOffice.UI.Controls.Services.IContextMenuFactory contextMenus, ISlideKeyNavigation slideKeys)
{
    private readonly SlideListAccessibility _accessibility = new(state, host);

    private readonly DeckViewState _state = state;
    private readonly IDeckViewHost _host = host;
    private readonly Presentation _deck = state.Deck;
    private readonly DeckActions _actions = state.Actions;
    private readonly ITextCatalog _texts = state.Texts;
    private readonly ISlideRenderer _renderer = renderer;
    private readonly DeckSlideTiles _tiles = new(state, renderer, stillImages);
    private readonly DeckMasterViews _masters = masters;
    private readonly DeckTextCorrection _correction = correction;

    private DeckNotesPane? _modeNotes;
    private Control? _modeNotesRoot;
    private DeckNotesTyping? _modeNotesTyping;
    private Slide? _modeNotesSlide;
    private TextBox? _outlineEditor;
    private readonly OutlineTypingPause _outlinePause = new(TimeSpan.FromMilliseconds(400));

    public Control Build(DeckViewMode mode, Control normal) => mode switch
    {
        DeckViewMode.Sorter => BuildSorter(),
        DeckViewMode.Notes => BuildNotes(),
        DeckViewMode.Master => _masters.BuildMaster(),
        DeckViewMode.NotesMaster => _masters.BuildPrintMaster(PrintMasterKind.Notes),
        DeckViewMode.HandoutMaster => _masters.BuildPrintMaster(PrintMasterKind.Handout),
        _ => normal,
    };

    public void CommitPendingEdits(Slide? slide)
    {
        if (_modeNotesSlide is { } shown && _modeNotes is { IsVisible: true } notes && TopLevel.GetTopLevel(notes) is not null && _deck.Slides.Contains(shown)) _actions.SetNotes(shown, notes.Field.Text);
        if (_outlineEditor is { } outline && TopLevel.GetTopLevel(outline) is not null) ApplyOutline(outline.Text ?? string.Empty);
    }

    public PulseOffice.UI.Controls.Text.Editing.RichTextField? ActiveNotes() =>
        _modeNotes is { IsActive: true } notes && TopLevel.GetTopLevel(notes) is not null ? notes.Field : null;

    public bool FormatNotes(Func<PulseOffice.Text.Rich.RichText, (int Start, int End)?, PulseOffice.Text.Rich.RichText> transform)
    {
        if (ActiveNotes() is not { } field || _modeNotesSlide is not { } slide || !_deck.Slides.Contains(slide)) return false;
        field.Format(transform);
        _actions.SetNotes(slide, field.Text);
        return true;
    }

    private SlideTileInteraction? _sorterInteraction;

    public Control? SorterPanel => _sorterStrip?.Panel;

    private SlideSorterStrip? _sorterStrip;
    private Control? _sorterView;
    private readonly Dictionary<Border, SlideTile> _sorterTiles = [];

    private Control BuildSorter()
    {
        if (_sorterStrip is null || _sorterView is null)
        {
            _sorterStrip = new SlideSorterStrip(m => new Thickness(m.SpacingLarge), SorterFrame, sectionHeaders, stripLayout,
                () => sizes.SorterSlide, m => new Thickness(m.SpacingSmall), (double)_deck.Size.Height.Value / _deck.Size.Width.Value, PresentSorterSlot);
            _accessibility.Present(_sorterStrip.Panel);
            new SlideListKeys(_state, _host, slideKeys, new ArrangedRows(() => _sorterStrip?.Panel), () => _sorterStrip?.Frames ?? [],
                () => _host.SetViewMode(DeckViewMode.Normal), () => _sorterTakesFocus = true).Attach(_sorterStrip.Panel);
            var drag = new SlideDragSession(sectionHeaders, _deck, _actions, horizontal: true) { Companions = _state.DraggedSlides };
            _sorterInteraction = new SlideTileInteraction(_state, _host, contextMenus, drag, () => _sorterStrip?.Panel, () => _sorterStrip?.Frames ?? [])
            {
                FocusTarget = CurrentSorterFrame,
            };
            _sorterView = new SlideSorterView(_sorterStrip, _texts["deck.sorter.size"], sizes);
        }
        _sorterStrip.Update(_deck, _state.Current);
        var live = _sorterStrip.Frames.OfType<PulseOffice.UI.Controls.Panels.ViewportLazySlot>().Where(slot => slot.IsRealized).Select(slot => slot.Content).OfType<Border>().ToHashSet();
        foreach (var gone in _sorterTiles.Keys.Where(frame => !live.Contains(frame)).ToList()) _sorterTiles.Remove(gone);
        foreach (var tile in _sorterTiles.Values)
        {
            _tiles.Mark(tile);
            tile.Frame.IsTabStop = ReferenceEquals(tile.Slide, _state.Current);
            _accessibility.Name(tile.Frame, tile.Slide);
        }
        if (_sorterTakesFocus) FocusCurrentSorterSlot();
        return _sorterView;
    }

    private bool _sorterTakesFocus;

    private void PresentSorterSlot(PulseOffice.UI.Controls.Panels.ViewportLazySlot slot, Slide slide)
    {
        if (slot.Selection is null) _accessibility.Present(slot, slide);
        _accessibility.Name(slot, slide);
        slot.SelectionChanged();
    }

    private void FocusCurrentSorterSlot()
    {
        _sorterTakesFocus = false;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_state.Current is not { } current || _sorterStrip?.Frames.ElementAtOrDefault(_deck.IndexOf(current)) is not PulseOffice.UI.Controls.Panels.ViewportLazySlot slot) return;
            slot.Realize();
            slot.Content.Focus(NavigationMethod.Directional);
            slot.BringIntoView();
        });
    }

    private Border SorterFrame(Slide slide)
    {
        var tile = _tiles.Create(slide, _deck.IndexOf(slide));
        var frame = tile.Frame;
        _sorterTiles[frame] = tile;

        frame.Focusable = true;
        frame.IsTabStop = ReferenceEquals(slide, _state.Current);
        frame.FocusAdorner = null;
        _accessibility.Name(frame, slide);
        frame.GotFocus += (_, _) => frame.Themed(Border.BackgroundProperty, Palette.Keys.Pressed);
        frame.LostFocus += (_, _) => frame.Background = Brushes.Transparent;
        _sorterInteraction?.Attach(frame, slide);
        frame.DoubleTapped += (_, _) => { _host.Select(slide); _host.SetViewMode(DeckViewMode.Normal); };
        return frame;
    }

    private Control? CurrentSorterFrame() =>
        _sorterTiles.FirstOrDefault(pair => ReferenceEquals(pair.Value.Slide, _state.Current)).Key;

    private Control BuildNotes()
    {
        if (_modeNotes is { } kept && _modeNotesRoot is { } root && _modeNotesTyping is { } typing && kept.Box.IsKeyboardFocusWithin
            && ReferenceEquals(_modeNotesSlide, _state.Current) && _state.Current is { } editing)
        {
            if (typing.Differs(editing))
            {
                var caret = kept.Box.CaretIndex;
                kept.Load(editing, _deck.ThemeOf(editing));
                kept.Box.CaretIndex = Math.Clamp(caret, 0, kept.Box.Text?.Length ?? 0);
            }
            return root;
        }

        var canvas = new SlideView(_renderer)
        {
            Deck = _deck,
            Size = _deck.Size, DeckTheme = _deck.Theme, Master = _deck.Master,
        }.Sized(SlideView.PaddingProperty, m => m.SpacingLarge);
        canvas.Chrome = _state.ChromeFor(_state.Current);
        canvas.Fields = new PulseOffice.Presentations.SlideFieldsFactory().For(_deck, _state.Current);
        canvas.Show(_state.Current);

        var pane = new DeckNotesPane(_texts, notesServices, 160, 320).Sized(DeckNotesPane.MarginProperty, m => new Thickness(m.SpacingLarge));
        _modeNotesSlide = _state.Current;
        if (_state.Current is { } shown)
        {
            pane.WithNavigation(_deck.IndexOf(shown), _deck.Slides.Count, _host.GoToSlide);
            pane.Load(shown, _deck.ThemeOf(shown));
        }
        pane.Box.LostFocus += (_, _) =>
        {
            if (_modeNotesSlide is { } slide && _deck.Slides.Contains(slide)) _actions.SetNotes(slide, pane.Field.Text);
        };
        pane.Engaged += (_, _) => _host.Reannounce();
        _modeNotes = pane;
        _modeNotesTyping = new DeckNotesTyping(pane, _actions, () => _modeNotesSlide is { } slide && _deck.Slides.Contains(slide) ? slide : null);

        var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        Grid.SetRow(canvas, 0);
        Grid.SetRow(pane, 1);
        grid.Children.Add(canvas);
        grid.Children.Add(pane);

        _modeNotesRoot = new Border { Child = grid }.Themed(Border.BackgroundProperty, Palette.Keys.Canvas);
        return _modeNotesRoot;
    }

    public Control OutlinePane()
    {
        if (_outlineEditor is { } shown && shown.IsKeyboardFocusWithin && shown.Parent is Control pane) return pane;
        var editor = new DeckOutlineEditor(_texts["command.deck.view.outline.title"])
        {
            Text = BuildOutlineText(),
        }.Sized(DeckOutlineEditor.MarginProperty, m => new Thickness(m.SpacingSmall, 0, m.SpacingMedium, m.SpacingMedium));
        editor.LostFocus += (_, _) => ApplyOutline(editor.Text ?? string.Empty);
        editor.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.KeyModifiers != (KeyModifiers.Alt | KeyModifiers.Shift) || e.Key is not (Key.Up or Key.Down)) return;
            MoveOutlineBlock(editor, e.Key == Key.Up);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        editor.AddHandler(TextBox.CuttingToClipboardEvent, (_, _) => DetachCutBlocks(editor), Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        editor.TextChanged += (_, _) =>
        {
            ReattachCutBlocks(editor.Text ?? string.Empty);
            if (editor.IsKeyboardFocusWithin) _outlinePause.Restart(() =>
            {
                if (ReferenceEquals(_outlineEditor, editor) && TopLevel.GetTopLevel(editor) is not null) ApplyOutline(editor.Text ?? string.Empty);
            });
        };
        editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.CaretIndexProperty && editor.IsKeyboardFocusWithin) FollowOutlineCaret(editor);
        };
        _outlineEditor = editor;

        return new Border { Child = editor }.Themed(Border.BackgroundProperty, Palette.Keys.Canvas);
    }

    private void FollowOutlineCaret(DeckOutlineEditor editor)
    {
        var text = editor.Text ?? string.Empty;
        var caret = Math.Clamp(editor.CaretIndex, 0, text.Length);
        var lines = text[..caret].Replace("\r\n", "\n").Split('\n');
        var index = lines.Count(line => line.Length == 0 || line[0] is not ('\t' or ' ')) - 1;
        if (index < 0 || index >= _outlineSlides.Count || index >= _deck.Slides.Count) return;
        if (_state.Current is { } current && _deck.IndexOf(current) == index) return;
        _host.GoToSlide(index);
    }

    private string BuildOutlineText()
    {
        var text = _outlineText.Render(_deck.Slides);
        _outlineCut = [];
        _outlineDetached = [];
        _outlineSlides = [.. _deck.Slides];
        _outlineEntries = _outlineText.Parse(text);
        _outlineOriginal = [.. _outlineText.Parse(text).SelectMany(entry => entry.Body.Select(line => line.Text).Prepend(entry.Title))];
        return text;
    }

    private readonly IDeckOutlineText _outlineText = outlineText;

    private readonly IOutlineSlideMatching _outlineMatching = outlineMatching;

    private readonly IOutlineBlockMove _outlineMove = outlineMove;

    private HashSet<string> _outlineOriginal = [];

    private List<Slide> _outlineSlides = [];

    private IReadOnlyList<OutlineEntry> _outlineEntries = [];

    private readonly IOutlineBlockTransfer _outlineTransfer = outlineTransfer;

    private List<(Slide Slide, OutlineEntry Original, OutlineEntry Shown)> _outlineCut = [];

    private List<Slide> _outlineDetached = [];

    private IReadOnlyList<OutlineEntry> _outlineAfterCut = [];

    private void DetachCutBlocks(TextBox editor)
    {
        var text = editor.Text ?? string.Empty;
        var start = Math.Min(editor.SelectionStart, editor.SelectionEnd);
        var length = Math.Abs(editor.SelectionEnd - editor.SelectionStart);
        var shown = _outlineText.Parse(text);
        if (_outlineTransfer.Covered(text, start, length) is not { } range
            || shown.Count != _outlineSlides.Count || shown.Count != _outlineEntries.Count) return;
        _outlineCut = [.. Enumerable.Range(range.First, range.Count).Select(index => (_outlineSlides[index], _outlineEntries[index], shown[index]))];
        _outlineDetached.AddRange(_outlineCut.Select(cut => cut.Slide));
        _outlineSlides.RemoveRange(range.First, range.Count);
        var entries = _outlineEntries.ToList();
        entries.RemoveRange(range.First, range.Count);
        _outlineEntries = entries;
        _outlineAfterCut = [.. shown.Take(range.First).Concat(shown.Skip(range.First + range.Count))];
        if (_outlineTransfer.RemovalStart(text, start, length) is var removal && removal != start)
        {
            editor.SelectionStart = removal;
            editor.SelectionEnd = start + length;
        }
    }

    private void ReattachCutBlocks(string text)
    {
        if (_outlineCut.Count == 0) return;
        var shown = _outlineText.Parse(text);
        if (shown.Count == _outlineAfterCut.Count) return;
        var cut = _outlineCut;
        _outlineCut = [];
        if (_outlineAfterCut.Count != _outlineSlides.Count
            || _outlineTransfer.InsertedAt(_outlineAfterCut, shown, [.. cut.Select(item => item.Shown)]) is not { } at) return;
        _outlineSlides.InsertRange(at, cut.Select(item => item.Slide));
        var entries = _outlineEntries.ToList();
        entries.InsertRange(at, cut.Select(item => item.Original));
        _outlineEntries = entries;
        foreach (var item in cut) _outlineDetached.Remove(item.Slide);
    }

    private void MoveOutlineBlock(TextBox editor, bool up)
    {
        var text = editor.Text ?? string.Empty;
        var caret = Math.Clamp(editor.CaretIndex, 0, text.Length);
        var normalized = text.Replace("\r\n", "\n");
        var line = text[..caret].Replace("\r\n", "\n").Count(c => c == '\n');
        var (block, blocks) = _outlineMove.Locate(normalized, line);
        var (moved, at) = _outlineMove.Move(normalized, line, up);
        if (moved == normalized) return;
        FollowBlockMove(block, up ? block - 1 : block + 1, blocks);
        editor.Text = moved;
        var lines = moved.Split('\n');
        editor.CaretIndex = lines.Take(at).Sum(part => part.Length + 1);
    }

    private void FollowBlockMove(int block, int other, int blocks)
    {
        if (blocks != _outlineSlides.Count || blocks != _outlineEntries.Count || block < 0 || other < 0 || block >= blocks || other >= blocks) return;
        (_outlineSlides[block], _outlineSlides[other]) = (_outlineSlides[other], _outlineSlides[block]);
        var entries = _outlineEntries.ToList();
        (entries[block], entries[other]) = (entries[other], entries[block]);
        _outlineEntries = entries;
    }

    private string CorrectedLine(string line) => _outlineOriginal.Contains(line) ? line : _correction.Corrected(line);

    private void ApplyOutline(string text)
    {
        var entries = _outlineText.Parse(text)
            .Select(entry => new OutlineEntry(CorrectedLine(entry.Title), [.. entry.Body.Select(line => line with { Text = CorrectedLine(line.Text) })]))
            .ToList();
        var originals = _outlineSlides.Where(slide => _deck.IndexOf(slide) >= 0).ToList();
        IReadOnlyList<int?> matches = originals.Count == _outlineSlides.Count
            ? _outlineMatching.Match(_outlineEntries, entries)
            : [.. entries.Select((_, index) => index < originals.Count ? (int?)index : null)];
        if (originals.Count != _outlineSlides.Count) _outlineSlides = originals;

        var changes = new List<(Slide Slide, string Title, IReadOnlyList<OutlineLine> Body)>();
        for (var i = 0; i < entries.Count; i++)
            if (matches[i] is { } kept) changes.Add((_outlineSlides[kept], entries[i].Title, entries[i].Body));
        var used = matches.OfType<int>().ToHashSet();
        var removed = _outlineSlides.Where((_, index) => !used.Contains(index))
            .Concat(_outlineDetached.Where(slide => _deck.IndexOf(slide) >= 0)).ToList();
        _outlineDetached = [];
        _outlineCut = [];
        if (removed.Count == 0 && changes.Count == entries.Count && changes.Select(change => change.Slide).SequenceEqual(_deck.Slides)
            && entries.Count == _outlineSlides.Count && OutlineUnchanged(entries)) return;

        using var step = _actions.History.BeginTransaction(_texts["deck.action.editText"]);
        _actions.SetSlideOutline(changes);

        var order = new List<Slide>();
        for (var i = 0; i < entries.Count; i++)
        {
            if (matches[i] is { } kept) { order.Add(_outlineSlides[kept]); continue; }
            var entry = entries[i];
            if (entry.Title.Length == 0 && entry.Body.All(line => line.Text.Length == 0)) continue;
            var after = order.Count == 0 ? -1 : _deck.IndexOf(order[^1]);
            var created = _actions.InsertOutlineSlides(after,
                [new OutlineSlide(entry.Title, [.. entry.Body.Select(line => new TextParagraph(line.Text) { BulletLevel = line.Level })], TakesLayoutLists: true)],
                "deck.action.editText");
            if (created.Count > 0) order.Add(created[0]);
        }

        foreach (var slide in removed) _actions.DeleteSlide(slide);
        for (var position = 0; position < order.Count; position++)
            if (_deck.IndexOf(order[position]) != position && _deck.IndexOf(order[position]) >= 0) _actions.MoveSlide(order[position], position);

        _outlineSlides = [.. _deck.Slides];
        _outlineEntries = entries;
    }

    private bool OutlineUnchanged(IReadOnlyList<OutlineEntry> entries) =>
        entries.Count == _outlineEntries.Count
        && entries.Select((entry, index) => entry.Title == _outlineEntries[index].Title && entry.Body.SequenceEqual(_outlineEntries[index].Body)).All(same => same);
}
