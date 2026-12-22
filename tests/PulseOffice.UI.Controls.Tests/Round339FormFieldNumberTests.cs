using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using PulseOffice.Document.Forms;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Forms;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round339FormFieldNumberTests
{
    private sealed class Italian : IInterfaceCulture
    {
        public CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("it-IT");
    }

    private sealed class Typing : IFieldTextPopup
    {
        public Action<string>? Typed { get; private set; }

        public bool IsOpen => Typed is not null;

        public void Show(Control host, Rect field, FieldText text, Action<string> typed) => Typed = typed;
    }

    private static FormControlProperties Typed(FormControlProperties control, string text)
    {
        var typing = new Typing();
        FormControlProperties? result = null;
        new FormControlFieldEditor(null!, typing, new Italian()).Edit(new Border(), default, FormControlKind.NumericField, control, changed => result = changed);
        typing.Typed!(text);
        return result!;
    }

    [Fact]
    public void A_numeric_field_parses_in_the_interface_language_formats_and_refuses_letters()
    {
        var control = new FormControlProperties { ThousandsSeparator = true, Range = new NumericRange(0, 2000, 1, 10), Value = new FormControlValue { Text = "5,00", Number = 5 } };

        var parsed = Typed(control, "1.234,5");
        var clamped = Typed(control, "9999");
        var refused = Typed(control, "12ab");

        Assert.Equal(1234.5, parsed.Value.Number);
        Assert.Equal("1.234,50", parsed.Value.Text);
        Assert.Equal(2000, clamped.Value.Number);
        Assert.Equal(control.Value, refused.Value);
    }

    [Fact]
    public Task The_field_editor_uses_the_size_the_field_is_drawn_with() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var host = new Border { Width = 200, Height = 60 };
        var window = new Window { Content = host };
        window.Show();
        var popup = new FieldTextPopup();

        popup.Show(host, new Rect(0, 0, 100, 24), new FieldText("12"), _ => { });

        Assert.Equal(FieldTextPopup.FieldFontSize, popup.Box!.FontSize);
        window.Close();
    }, CancellationToken.None);
}
