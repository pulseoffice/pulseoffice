using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Text.Rich.Tests;

public sealed class GuiBatteryD21FieldTests
{
    [Theory]
    [InlineData(TextFieldKind.SlideTitle)]
    [InlineData(TextFieldKind.Author)]
    [InlineData(TextFieldKind.FileName)]
    public void Text_fields_of_an_unset_context_resolve_to_empty_text(TextFieldKind kind) =>
        Assert.Equal(string.Empty, new TextFieldResolver().Resolve(kind, default(TextFields)));
}
