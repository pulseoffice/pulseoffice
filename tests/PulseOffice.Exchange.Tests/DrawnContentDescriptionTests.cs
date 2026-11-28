using PulseOffice.Document.Forms;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Exchange.Description;
using Xunit;

namespace PulseOffice.Exchange.Tests;

public sealed class DrawnContentDescriptionTests
{
    private readonly ContentDescriber _describer = new();

    [Fact]
    public void A_drawn_shape_is_described_with_its_paragraphs_and_run_formatting()
    {
        var shape = new ShapeObject
        {
            Id = "s",
            Shape = ShapeKind.Rectangle,
            Text = "Plain bold\nSecond",
            Runs = [new ShapeTextRun("Plain "), new ShapeTextRun("bold") { Bold = true, ColorHex = "#FF0000", Size = 20 }, new ShapeTextRun("\nSecond")],
        };

        var paragraphs = Assert.IsAssignableFrom<IReadOnlyList<IDictionary<string, object?>>>(_describer.Object(shape)["paragraphs"]);

        Assert.Equal(2, paragraphs.Count);
        var runs = Assert.IsAssignableFrom<IReadOnlyList<IDictionary<string, object?>>>(paragraphs[0]["runs"]);
        var bold = Assert.Single(runs, run => (string?)run["text"] == "bold");
        Assert.Equal(true, bold["bold"]);
        Assert.Equal("#FF0000", bold["color"]);
        Assert.Equal("Second", paragraphs[1]["text"]);
    }

    [Fact]
    public void A_shape_without_text_has_no_paragraphs()
    {
        Assert.False(_describer.Object(new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }).ContainsKey("paragraphs"));
    }

    [Fact]
    public void A_form_control_is_described_with_its_link_items_and_value()
    {
        var control = new FormControlObject
        {
            Id = "c",
            ControlKind = FormControlKind.ListBox,
            Properties = new FormControlProperties
            {
                Name = "Choice",
                LinkedCell = "B2",
                Items = ["one", "two"],
                Value = new FormControlValue { SelectedIndices = [1] },
            },
        };

        var description = _describer.Object(control);

        Assert.Equal("ListBox", description["controlKind"]);
        Assert.Equal("Choice", description["controlName"]);
        Assert.Equal("B2", description["linkedCell"]);
        Assert.Equal(new[] { 2 }, Assert.IsType<List<int>>(description["selected"]));
    }
}
