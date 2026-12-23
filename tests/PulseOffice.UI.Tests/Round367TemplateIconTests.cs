using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class Round367TemplateIconTests
{
    [Theory]
    [InlineData("shell.file.openTemplate")]
    [InlineData("shell.file.saveAsTemplate")]
    public void Template_commands_have_an_icon(string command) => Assert.NotNull(new IconCatalog().Find(command));
}
