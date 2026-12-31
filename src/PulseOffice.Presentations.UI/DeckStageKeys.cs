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

internal sealed class DeckStageKeys(DeckViewState state, IDeckViewHost host, DeckTextEditing text, DeckShapeTextEditing shapes, DeckCanvasEditing canvasEditing, IDeckDrawingState drawing, ISlideKeyNavigation slideKeys, PulseOffice.UI.Controls.Services.IDocumentKeyScope keys, PulseOffice.UI.Controls.Shortcuts.TypingChordGuard chords, PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys nudges, IDeckTableKeys tableKeys, DeckTableCellEditor cellEditor, ISlideObjectCycle objectCycle, DeckPathKeys pathKeys, DeckChromeKeys chromeKeys)
{
    private static readonly PulseOffice.UI.Controls.Shapes.NudgeSteps TwipSteps = new(120, 15);
    private readonly DeckViewState _state = state;
    private readonly IDeckViewHost _host = host;
    private readonly Presentation _deck = state.Deck;
    private readonly DeckActions _actions = state.Actions;
    private readonly SlideView _canvas = state.Canvas;
    private readonly DeckTextEditing _text = text;
    private readonly DeckShapeTextEditing _shapes = shapes;
    private readonly DeckCanvasEditing _canvasEditing = canvasEditing;
    private readonly IDeckDrawingState _drawing = drawing;
    private readonly ISlideKeyNavigation _slideKeys = slideKeys;
    private readonly PulseOffice.UI.Controls.Services.IDocumentKeyScope _keys = keys;
    private readonly PulseOffice.UI.Controls.Shortcuts.TypingChordGuard _chords = chords;

    private bool IsTextInput(object? source)
    {
        for (var node = source as Avalonia.Visual; node is not null && !ReferenceEquals(node, _host.View); node = Avalonia.VisualTree.VisualExtensions.GetVisualParent(node))
            if (node is TextBox or PulseOffice.UI.Controls.Text.ITextEditingTarget) return true;
        return false;
    }

    public void TextInput(TextInputEventArgs e)
    {
        if (e.Handled || _text.Editor is not null || _actions.IsReadOnly || IsTextInput(e.Source)) return;
        if (!ReferenceEquals(e.Source, _host.View) && !_keys.FromSurface(e.Source, _canvas)) return;
        if (_chords.Rejects(e) || e.Text is not { } typed || _canvas.Selection.Count > 1) return;
        if (_shapes.Editor.IsEditing) return;
        if (TypeIntoCell(typed))
        {
            e.Handled = true;
            return;
        }
        _canvas.SelectMotionPath(null);
        if (_state.Current?.Find(_state.Selected?.Id ?? string.Empty) is ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject } shapeElement)
        {
            _shapes.BeginShapeText(shapeElement, typed);
            e.Handled = true;
            return;
        }
        if (_state.Current is null || _state.Selected is null || _state.Current.Find(_state.Selected.Id) is not TextElement text) return;

        _text.BeginEdit(text);
        if (_text.Editor is not { } editor) return;

        editor.Text = (editor.Text ?? string.Empty) + typed;
        editor.CaretIndex = editor.Text.Length;
        e.Handled = true;
    }

    public void KeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _drawing.Active)
        {
            _drawing.Leave();
            e.Handled = true;
            return;
        }

        if (e.Handled || IsTextInput(e.Source) || !ReferenceEquals(e.Source, _host.View) && !_keys.FromSurface(e.Source, _canvas)) return;
        if (_text.Editor is null && !_shapes.Editor.IsEditing)
        {
            if (chromeKeys.KeyDown(e, _canvas, _state.Target?.Chrome(), _actions.IsReadOnly, TwipSteps)) return;
            if (_canvas.SelectedMotionPath is null && _canvas.PathInEditing() is null && chromeKeys.Cycle(e, _canvas, objectCycle)) return;
        }
        if (_text.Editor is null && _state.Selected is null && _state.Current is not null && !_shapes.Editor.IsEditing
            && _slideKeys.Target(e.Key, e.KeyModifiers, _deck.IndexOf(_state.Current), _deck.Slides.Count, listFocused: false) is { } slideTarget)
        {
            _host.GoToSlide(slideTarget);
            e.Handled = true;
            return;
        }
        if (_text.Editor is null && !_shapes.Editor.IsEditing && pathKeys.KeyDown(e, TwipSteps)) return;
        if (CycleObjects(e)) return;
        if (_text.Editor is not null || _state.Current is null || _state.Selected is null) return;
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
        {
            _canvas.ClearSelection();
            e.Handled = true;
            return;
        }
        if (_state.Current.Find(_state.Selected.Id) is not { } element) return;

        var ids = _canvas.Selection.Select(s => s.Id).ToList();
        if (ids.Count == 0) ids.Add(element.Id);

        if (e.Key is Key.Enter or Key.F2 && e.KeyModifiers == KeyModifiers.None && ids.Count == 1 && element is ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject } shapeElement && !_actions.IsReadOnly)
        {
            _shapes.BeginShapeText(shapeElement, null);
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Enter or Key.F2 && e.KeyModifiers == KeyModifiers.None && ids.Count == 1 && element is TextElement text && !_actions.IsReadOnly)
        {
            _text.BeginEdit(text);
            e.Handled = true;
            return;
        }

        if (ids.Count == 1 && TableKey(e, _state.Current, element)) return;

        if (e.Key is Key.Delete or Key.Back)
        {
            if (_actions.IsReadOnly) return;
            _actions.DeleteElements(_state.Current, [.. ids.Select(_state.Current.Find).OfType<SlideElement>()], "deck.action.deleteObject");
            _state.Selected = null;
            _state.SelectedText = null;
            _canvas.SelectedElement = null;
            e.Handled = true;
            return;
        }

        if (nudges.Read(PulseOffice.Foundation.Modules.ModuleKind.Presentations, e.Key, e.KeyModifiers) is not { } nudge) return;

        Nudge(ids, nudge);
        e.Handled = true;
    }

    private bool CycleObjects(KeyEventArgs e)
    {
        if (e.Key != Key.Tab || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift)) return false;
        if (_text.Editor is not null || _shapes.Editor.IsEditing || _state.Current is not { } slide) return false;
        if (_state.Selected is { } selected && _state.Options.TableCells is { } cells && cells.ElementId == selected.Id) return false;
        if (objectCycle.Next(slide, _state.Selected?.Id, e.KeyModifiers == KeyModifiers.Shift) is not { } next) return false;
        _canvas.EnsureSelected(next);
        _canvas.Focus(NavigationMethod.Tab);
        e.Handled = true;
        return true;
    }

    public bool Nudge(PulseOffice.UI.Controls.Shapes.ObjectNudge nudge)
    {
        if (_text.Editor is null && !_actions.IsReadOnly && _state.Target?.Chrome() is { } chrome) return chromeKeys.Nudge(chrome, nudge, TwipSteps);
        if (_text.Editor is not null || _state.Current is null || _state.Selected is null || _state.Current.Find(_state.Selected.Id) is not { } element) return false;
        if (!_shapes.Editor.IsEditing && pathKeys.Nudge(nudge, TwipSteps)) return true;
        var ids = _canvas.Selection.Select(s => s.Id).ToList();
        if (ids.Count == 0) ids.Add(element.Id);
        Nudge(ids, nudge);
        return true;
    }

    private void Nudge(List<string> ids, PulseOffice.UI.Controls.Shapes.ObjectNudge nudge)
    {
        if (nudge.Resizes) _canvasEditing.ResizeBy(ids, nudge, TwipSteps);
        else
        {
            var (dx, dy) = nudge.Distance(TwipSteps);
            _canvasEditing.MoveBy(ids, (int)dx, (int)dy);
        }
    }

    private bool TypeIntoCell(string typed)
    {
        if (_state.Current is not { } slide || _state.Selected is null || typed.Length == 0 || typed.Any(char.IsControl)) return false;
        if (slide.Find(_state.Selected.Id) is not ObjectElement { Content: PulseOffice.Document.Embedding.DataTableObject } element) return false;
        if (_actions.IsReadOnly) return false;
        var range = _state.Options.TableCells is { } cells && cells.ElementId == element.Id ? cells.Range : new PulseOffice.Document.Tables.TableCellRange(0, 0, 0, 0);
        return cellEditor.Begin(slide, element, range, typed);
    }

    private bool TableKey(KeyEventArgs e, Slide slide, SlideElement element)
    {
        if (element is not ObjectElement { Content: PulseOffice.Document.Embedding.DataTableObject table }) return false;
        if (_state.Options.TableCells is not { } cells || cells.ElementId != element.Id) return false;
        if (e.Key is Key.Enter or Key.F2 && e.KeyModifiers == KeyModifiers.None && !_actions.IsReadOnly && element is ObjectElement tableElement)
        {
            cellEditor.Begin(slide, tableElement, cells.Range, null);
            e.Handled = true;
            return true;
        }
        if (tableKeys.Read(table, cells.Range, e.Key, e.KeyModifiers) is not { } outcome) return false;
        if (outcome is not TableKeyMove)
        {
            if (_actions.IsReadOnly) return false;
            _actions.EditTable(slide, element.Id, current => tableKeys.Apply(current, outcome));
            _state.Selected = slide.Find(element.Id);
            _canvas.SelectedElement = _state.Selected;
        }
        _state.Options.SetTableCells((element.Id, outcome.Range));
        e.Handled = true;
        return true;
    }
}
