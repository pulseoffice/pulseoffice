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

internal sealed class DeckCanvasMenus(DeckViewState state, IDeckViewHost host, DeckTextEditing text, DeckShapeTextEditing shapes, DeckFilmstrip filmstrip, ControlAncestry ancestry, PulseOffice.UI.Controls.Services.IContextMenuFactory contextMenus, ICanvasContextChooser contextChooser, PulseOffice.UI.Controls.Services.IContextMenuKey menuKey, IDeckDrawingState drawing)
{
    private readonly DeckViewState _state = state;
    private readonly IDeckViewHost _host = host;
    private readonly SlideView _canvas = state.Canvas;
    private readonly DeckViewOptions _options = state.Options;
    private readonly DeckTextEditing _text = text;
    private readonly DeckShapeTextEditing _shapes = shapes;
    private readonly DeckFilmstrip _filmstrip = filmstrip;
    private readonly ControlAncestry _ancestry = ancestry;
    private readonly PulseOffice.UI.Controls.Services.IContextMenuFactory _contextMenus = contextMenus;
    private readonly ICanvasContextChooser _contextChooser = contextChooser;
    private readonly PulseOffice.UI.Controls.Services.IContextMenuKey _menuKey = menuKey;
    private readonly IDeckDrawingState _drawing = drawing;

    public PulseOffice.UI.Controls.Spelling.ISpellingMenu? SpellingMenu { get; set; }

    public IDeckSpelling? Spelling { get; set; }

    private IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice> SpellingChoices(TextBox box, Point? pointer = null)
    {
        if (SpellingMenu is not { } menu || Spelling is not { } spelling) return [];
        var language = spelling.LanguageOf(_state.Deck).Canonical;
        if (ReferenceEquals(box, _text.Editor) && _state.Editing is { } element)
            return Choices(menu, box, pointer, language, paragraph => DeckSpellingScopes.Of(element.Id, paragraph));
        if (_shapes.Editor.IsEditing && ReferenceEquals(box, _shapes.Editor.Box) && _shapes.Editor.EditingId is { } id)
            return Choices(menu, box, pointer, language, paragraph => DeckSpellingScopes.Of(id, paragraph));
        return [];
    }

    private static IReadOnlyList<PulseOffice.UI.Controls.Services.ContextMenuChoice> Choices(PulseOffice.UI.Controls.Spelling.ISpellingMenu menu,
        TextBox box, Point? pointer, string? language, Func<int, string> scope) =>
        pointer is { } at ? menu.Choices(box, at, language, scope) : menu.Choices(box, language, scope);

    public Func<Control?> SorterPanel { get; set; } = () => null;

    private bool InSlideList(Control focused) =>
        _ancestry.IsInside(focused, _filmstrip.Panel) || SorterPanel() is { } sorter && _ancestry.IsInside(focused, sorter);

    public void OnMenuKey(object? sender, KeyEventArgs e)
    {
        if (!_menuKey.Matches(e)) return;
        if (TopLevel.GetTopLevel(_host.View)?.FocusManager?.GetFocusedElement() is Control focused && InSlideList(focused))
        {
            e.Handled = true;
            _contextMenus.OpenAt(SlideTileInteraction.MenuRoot, focused, Middle(focused));
            return;
        }
        Control? editor = _shapes.Editor.IsEditing ? _shapes.Editor.Box : _text.Editor;
        var target = editor is not null ? CanvasPressTarget.Editor
            : _state.Selected is not null || _canvas.SelectedChrome is not null ? CanvasPressTarget.Element
            : CanvasPressTarget.Empty;
        if (_contextChooser.RootFor(new CanvasPress(target, CanvasModeNow())) is not { } root) return;
        e.Handled = true;
        if (editor is null)
        {
            _contextMenus.OpenAt(root, _canvas, Middle(_canvas), () => _canvas.Focus());
            return;
        }
        _state.EditorMenuOpen = true;
        if (!_contextMenus.OpenAt(root, editor, Middle(editor), () =>
            {
                _state.EditorMenuOpen = false;
                editor.Focus();
            }, editor is TextBox box ? SpellingChoices(box) : null))
            _state.EditorMenuOpen = false;
    }

    private Rect Middle(Control control) => new(control.Bounds.Width / 2, control.Bounds.Height / 2, 1, 1);

    public bool OpenCanvasMenu(PointerPressedEventArgs e)
    {
        TextBox? editor = _text.Editor is { } box && e.Source is Control source && _text.InEditor(source)
            ? box
            : _shapes.Editor.IsEditing && e.Source is Control shapeSource && _ancestry.IsInside(shapeSource, _shapes.Editor) ? _shapes.Editor.Box
            : null;
        var path = editor is null && _canvas.PickMotionPath(e.GetPosition(_canvas));
        var chrome = editor is null && !path && _canvas.PickChrome(e.GetPosition(_canvas));
        var element = editor is not null || chrome ? null : path ? _canvas.SelectedElement : _canvas.ElementAt(e.GetPosition(_canvas));
        var target = editor is not null ? CanvasPressTarget.Editor
            : element is not null || chrome ? CanvasPressTarget.Element
            : CanvasPressTarget.Empty;

        if (_contextChooser.RootFor(new CanvasPress(target, CanvasModeNow())) is not { } root) return false;

        e.Handled = true;

        if (editor is null)
        {
            _text.CommitEditor();
            if (element is not null) _canvas.EnsureSelected(element);
            _canvas.Focus();
        }

        if (editor is null)
        {
            _contextMenus.Open(root, _canvas);
            return true;
        }

        _state.EditorMenuOpen = true;
        if (!_contextMenus.Open(root, editor, () =>
            {
                _state.EditorMenuOpen = false;
                editor.Focus();
            }, SpellingChoices(editor, e.GetPosition(editor))))
            _state.EditorMenuOpen = false;
        return true;
    }

    private CanvasMode CanvasModeNow() =>
        _drawing.EditingPoints ? CanvasMode.Points
        : _drawing.GluePoints ? CanvasMode.Glue
        : _drawing.Pen != DeckPen.None ? CanvasMode.Drawing
        : _options.Tool != CanvasPointerTool.Select ? CanvasMode.Tool
        : CanvasMode.Normal;
}
