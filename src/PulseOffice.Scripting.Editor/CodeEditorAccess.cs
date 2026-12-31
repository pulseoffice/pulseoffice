using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using AvaloniaEdit;

namespace PulseOffice.Scripting.Editor;

public sealed class CodeEditorAccess
{
    private readonly TextEditor _editor;
    private readonly string _name;
    private readonly Func<bool> _isCompleting;
    private int _spokenLine;
    private bool _isLeaving;

    public CodeEditorAccess(TextEditor editor, string name, string leaveHelp, Func<bool> isCompleting)
    {
        _editor = editor ?? throw new ArgumentNullException(nameof(editor));
        _name = name ?? throw new ArgumentNullException(nameof(name));
        _isCompleting = isCompleting ?? throw new ArgumentNullException(nameof(isCompleting));
        var area = editor.TextArea;
        AutomationProperties.SetControlTypeOverride(area, AutomationControlType.Edit);
        AutomationProperties.SetHelpText(area, leaveHelp);
        Speak();
        area.Caret.PositionChanged += (_, _) =>
        {
            if (area.Caret.Line != _spokenLine) Speak();
        };
        area.GotFocus += (_, _) => Speak();
        area.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    private void Speak()
    {
        _spokenLine = _editor.TextArea.Caret.Line;
        var document = _editor.Document;
        var text = document is not null && _spokenLine <= document.LineCount ? document.GetText(document.GetLineByNumber(_spokenLine)).Trim() : string.Empty;
        AutomationProperties.SetName(_editor.TextArea, $"{_name}, {_spokenLine}: {text}");
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftShift or Key.RightShift) return;
        var leaves = _isLeaving && e.Key == Key.Tab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift;
        _isLeaving = e is { Key: Key.Escape, KeyModifiers: KeyModifiers.None } && !_isCompleting();
        if (!leaves || TopLevel.GetTopLevel(_editor)?.FocusManager is not { } focus) return;
        e.Handled = focus.TryMoveFocus(e.KeyModifiers == KeyModifiers.Shift ? NavigationDirection.Previous : NavigationDirection.Next);
    }
}
