using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using AvaloniaEdit;
using PulseOffice.Scripting.Editor;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CodeEditorAccessTests(HeadlessDesktopSession headless)
{
    [Fact]
    public Task Escape_then_Tab_leaves_the_code_and_the_line_of_the_caret_is_its_name() => headless.Session.Dispatch(() =>
    {
        var editor = new TextEditor { Text = "first\nsecond" };
        _ = new CodeEditorAccess(editor, "Editor", "leave", () => false);
        var next = new Button();
        var window = new Window { Content = new StackPanel { Children = { editor, next } } };
        window.Show();
        editor.TextArea.Focus();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Editor, 1: first", AutomationProperties.GetName(editor.TextArea));
        window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal("Editor, 2: second", AutomationProperties.GetName(editor.TextArea));
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.False(next.IsFocused);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);

        Assert.True(next.IsFocused);
        window.Close();
    }, CancellationToken.None);
}
