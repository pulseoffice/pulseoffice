using Avalonia.Input;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;

namespace PulseOffice.Scripting.Editor;

internal sealed class MacroCompletion
{
    private readonly TextEditor _editor;
    private readonly Func<string, ScriptPosition, IReadOnlyList<CompletionItem>> _complete;
    private readonly string _diagnostic;
    private CompletionWindow? _window;

    public MacroCompletion(TextEditor editor, Func<string, ScriptPosition, IReadOnlyList<CompletionItem>> complete, string diagnostic)
    {
        _editor = editor;
        _complete = complete;
        _diagnostic = diagnostic;
        editor.TextArea.TextEntered += OnTextEntered;
        editor.TextArea.KeyDown += OnKeyDown;
    }

    public bool IsOpen => _window is not null;

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        if (e.Text is "." or "(") Show();
        else if (_window is not null && e.Text is " " or ";" or ")") _window?.Close();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
        Show();
        e.Handled = true;
    }

    private void Show()
    {
        var caret = _editor.TextArea.Caret;
        var items = _complete(_editor.Text, new ScriptPosition(caret.Line, caret.Column));
        if (items.Count == 0) return;

        _window?.Close();
        var window = new CompletionWindow(_editor.TextArea)
        {
            CloseAutomatically = true,
            MaxHeight = 260,
            StartOffset = WordStart(_editor.Text, _editor.CaretOffset),
        };
        foreach (var item in items.OrderByDescending(item => item.IsApiSymbol).ThenBy(item => item.Label, StringComparer.Ordinal))
            window.CompletionList.CompletionData.Add(new ScriptCompletionData(item, _diagnostic));
        window.Closed += (_, _) => _window = null;
        _window = window;
        window.Show();
    }

    private int WordStart(string text, int offset)
    {
        var start = Math.Clamp(offset, 0, text.Length);
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '$')) start--;
        return start;
    }
}
