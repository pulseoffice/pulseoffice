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
        var editor = new FormControlFieldEditor(choices, new RecordingPopup());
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
        var typing = new RecordingPopup();
        var editor = new FormControlFieldEditor(new RecordingPopup(), typing);
        FormControlProperties? result = null;

        editor.Edit(new Border(), default, FormControlKind.NumericField, new FormControlProperties { ReadOnly = true }, changed => result = changed);
        Assert.Null(typing.Chosen);
        editor.Edit(new Border(), default, FormControlKind.NumericField, new FormControlProperties(), changed => result = changed);
        typing.Chosen!("42");

        Assert.Equal("42", result!.Value.Text);
        Assert.Equal(42, result.Value.Number);
        Assert.False(editor.Edits(FormControlKind.CheckBox));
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
