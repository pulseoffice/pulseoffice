using PulseOffice.Desktop.Composition;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round373MenuGroupTests
{
    [Theory]
    [InlineData("ledger.comment.edit", "insert/comment")]
    [InlineData("ledger.formula.wizard", "insert/formula")]
    [InlineData("ledger.formula.autoSum", "insert/formula")]
    [InlineData("deck.insert.comment", "insert/comment")]
    [InlineData("ledger.insert.hyperlink", "insert/link")]
    public void Comments_and_functions_are_not_listed_under_links(string command, string path) =>
        Assert.Equal(path, PulseMenuLayout.Build().PathFor(command));
}
