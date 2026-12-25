using Avalonia;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich.Bidi;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class ShapeTextStartDirectionTests
{
    private static (ShapeTextEditor Editor, Avalonia.Controls.TextBox Box) Editing(string? text, bool rightToLeft)
    {
        var editor = new ShapeTextEditor();
        var shape = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle, Text = text };
        editor.Begin(new ShapeTextEditStart("s", shape, new ShapeTextPlacement(new Rect(0, 0, 200, 100), 1), new ShapeSurroundings()) { StartsRightToLeft = rightToLeft });
        return (editor, ((PulseOffice.UI.Controls.Text.Editing.InlineTextEditor)editor.Child!).Box);
    }

    [Theory]
    [InlineData(null, true, TextDirection.RightToLeft)]
    [InlineData(null, false, null)]
    [InlineData("Old", true, null)]
    public Task Text_typed_into_an_empty_shape_starts_in_the_direction_of_the_interface(string? before, bool rightToLeft, TextDirection? expected) =>
        MacroEventsViewTests.Session.Dispatch(() =>
        {
            var (editor, box) = Editing(before, rightToLeft);
            box.Text = before + "a\nb";
            box.Text = before ?? string.Empty;
            box.Text = before + "a\nb";
            var directions = new ShapeTextLists().Directions(editor.Commit()!.Edited);
            Assert.Equal([expected, expected], directions);
        }, CancellationToken.None);

    [Fact]
    public Task Leaving_an_empty_shape_changes_nothing() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var (editor, box) = Editing(null, true);
        Assert.False(editor.Commit()!.Changed);
        (editor, box) = Editing(null, true);
        box.Text = "a";
        box.Text = string.Empty;
        Assert.Null(editor.Commit()!.Edited.Directions);
    }, CancellationToken.None);
}
