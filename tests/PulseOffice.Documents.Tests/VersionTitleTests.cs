using PulseOffice.Document.Versions;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class VersionTitleTests
{
    [Theory]
    [InlineData("Version3", "", "3")]
    [InlineData("Version3", "first draft", "first draft")]
    [InlineData("Final", "", "Final")]
    [InlineData("Version", "", "Version")]
    public void A_version_is_shown_by_its_comment_or_its_number(string name, string comment, string title) =>
        Assert.Equal(title, new DocumentVersion { Name = name, Comment = comment, Content = [] }.Title);
}
