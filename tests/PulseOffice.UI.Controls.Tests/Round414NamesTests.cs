using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round414NamesTests
{
    [Fact]
    public void An_object_without_title_or_name_is_called_by_its_kind_and_ordinal_never_by_its_id()
    {
        var texts = new TextCatalog(UiLanguage.Italian);
        var first = new ShapeObject { Id = "object-fragment-1", Shape = ShapeKind.Rectangle };
        var second = new ShapeObject { Id = "object-fragment-2", Shape = ShapeKind.Rectangle };

        var name = new ObjectNames(texts).Readable(second, [first, second]);

        Assert.Equal(texts.Format("deck.element.shape", 2), name);
        Assert.Equal("Logo", new ObjectNames(texts).Readable(first with { Title = "Logo" }, [first]));
    }

    [Fact]
    public Task The_shape_text_field_takes_the_name_its_host_gives() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var shape = new ShapeObject { Id = "e", Shape = ShapeKind.Ellipse, Text = "Uno" };
        var editor = new ShapeTextEditor();

        editor.Begin(new ShapeTextEditStart(shape.Id, shape, new ShapeTextPlacement(new Rect(10, 20, 200, 100), 1), new ShapeSurroundings()) { Name = "Testo della forma" });

        Assert.Contains("Testo della forma", Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(editor).OfType<TextBox>().Select(AutomationProperties.GetName));
    }, CancellationToken.None);
}
