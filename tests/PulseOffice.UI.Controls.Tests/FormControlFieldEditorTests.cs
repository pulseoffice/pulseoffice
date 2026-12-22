using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Document.Forms;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Lists;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FormControlFieldEditorTests
{
    [Fact]
    public void Combo_box_drops_its_items_and_takes_the_chosen_one()
    {
        var choices = new RecordingPopup();
        var editor = new FormControlFieldEditor(choices, new RecordingText());
        FormControlProperties? result = null;

        editor.Edit(new Border(), new Rect(0, 0, 80, 20), FormControlKind.ComboBox, new FormControlProperties { Items = ["red", "green"] }, changed => result = changed);
        choices.Chosen!("green");

        Assert.Equal(["red", "green"], choices.Shown);
        Assert.Equal("green", result!.Value.Text);
        Assert.Equal([1], result.Value.SelectedIndices);
    }

    [Fact]
    public void Numeric_field_takes_typed_text_and_number_but_read_only_fields_open_nothing()
    {
        var typing = new RecordingText();
        var editor = new FormControlFieldEditor(new RecordingPopup(), typing);
        FormControlProperties? result = null;

        editor.Edit(new Border(), default, FormControlKind.NumericField, new FormControlProperties { ReadOnly = true }, changed => result = changed);
        Assert.Null(typing.Typed);
        editor.Edit(new Border(), default, FormControlKind.NumericField, new FormControlProperties(), changed => result = changed);
        typing.Typed!("42");

        Assert.Equal(42.0.ToString("F2", System.Globalization.CultureInfo.CurrentCulture), result!.Value.Text);
        Assert.Equal(42, result.Value.Number);
        Assert.False(editor.Edits(FormControlKind.CheckBox, new FormControlProperties()));
    }

    [Fact]
    public void Only_a_drop_down_list_box_opens_its_entries()
    {
        var choices = new RecordingPopup();
        var editor = new FormControlFieldEditor(choices, new RecordingText());
        var open = new FormControlProperties { Items = ["red", "green"], Value = new FormControlValue { SelectedIndices = [0] } };
        FormControlProperties? result = null;

        Assert.False(editor.Edits(FormControlKind.ListBox, open));
        editor.Edit(new Border(), default, FormControlKind.ListBox, open with { Dropdown = true }, changed => result = changed);
        choices.Chosen!("green");

        Assert.Equal([1], result!.Value.SelectedIndices);
        Assert.Null(result.Value.Text);
        Assert.Null(new FormControlInteraction().Press(FormControlKind.ListBox, open with { Dropdown = true }, 0.5, 0.5, 2, true, 40));
    }

    [Fact]
    public Task The_text_editor_covers_its_field_and_commits_on_Enter_or_leaving_but_not_on_Escape() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 300, Height = 100 };
        var window = new Window { Width = 300, Height = 100, Content = host };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var popup = new FieldTextPopup();
        var typed = new List<string>();
        var field = new Rect(10, 20, 120, 24);

        popup.Show(host, field, new FieldText("one"), typed.Add);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(popup.Box!.IsKeyboardFocusWithin);
        Assert.Equal(new Point(10, 20), popup.Box.TranslatePoint(default, host));
        Assert.Equal(24, popup.Box.Bounds.Height);
        popup.Box.Text = string.Empty;
        popup.Box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        Assert.False(popup.IsOpen);

        popup.Show(host, field, new FieldText("one"), typed.Add);
        popup.Box!.Text = "two";
        popup.Box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        Assert.False(popup.IsOpen);

        Assert.Equal([string.Empty], typed);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task An_open_list_takes_the_keyboard() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 300, Height = 200 };
        var window = new Window { Width = 300, Height = 200, Content = host };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var popup = new ChoiceListPopup(takesKeyboard: true);
        string? chosen = null;

        popup.Show(host, new Rect(0, 0, 80, 20), ["a", "b"], null, value => chosen = value);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.True(popup.HasFocusWithin);
        var focused = (InputElement)window.FocusManager!.GetFocusedElement()!;
        focused.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
        focused.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        Assert.Equal("b", chosen);
        window.Close();
    }, TestContext.Current.CancellationToken);

    private sealed class RecordingText : IFieldTextPopup
    {
        public Action<string>? Typed { get; private set; }

        public bool IsOpen => Typed is not null;

        public void Show(Control host, Rect field, FieldText text, Action<string> typed) => Typed = typed;
    }

    private sealed class RecordingPopup : IChoiceListPopup
    {
        public IReadOnlyList<string> Shown { get; private set; } = [];

        public Action<string>? Chosen { get; private set; }

        public bool IsOpen => Chosen is not null;

        public void Show(Control host, Rect anchor, IReadOnlyList<string> choices, string? current, Action<string> chosen, Action? closed = null)
        {
            Shown = choices;
            Chosen = chosen;
        }

        public void Close()
        {
        }

        public bool HandleKey(Key key) => false;
    }
}
