using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round387DocPropertyTests
{
    private readonly DocxFieldInstructions _fields = new(new PulseOffice.Formats.PreservedFieldTable(), new WordDatePictures());

    [Theory]
    [InlineData(" DOCPROPERTY Title ", TextFieldKind.Title)]
    [InlineData(" DOCPROPERTY \"author\" ", TextFieldKind.Author)]
    [InlineData(" DOCPROPERTY Comments ", TextFieldKind.Description)]
    [InlineData(" DOCPROPERTY LastSavedTime ", TextFieldKind.ModifiedDate)]
    [InlineData(" DOCPROPERTY Client ", TextFieldKind.CustomProperty)]
    public void Built_in_property_names_read_as_their_own_fields(string instruction, TextFieldKind kind)
    {
        Assert.Equal(kind, _fields.Parse(instruction)!.Kind);
    }
}
