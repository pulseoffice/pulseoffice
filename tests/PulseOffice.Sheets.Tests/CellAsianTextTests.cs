using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class CellAsianTextTests
{
    private readonly CellAsianText _asian = new();

    [Fact]
    public void Forbidden_characters_are_joined_and_mixed_scripts_spaced()
    {
        Assert.Equal("日本\u2060。", _asian.Prepare("日本。", CellAsianLayout.Default));
        Assert.Equal("日本\u2006abc", _asian.Prepare("日本abc", CellAsianLayout.Default));
        Assert.Equal("日本abc", _asian.Prepare("日本abc", new CellAsianLayout(true, true, false)));
        Assert.Equal("plain text.", _asian.Prepare("plain text.", CellAsianLayout.Default));
        Assert.True(_asian.Hangs("日本。", CellAsianLayout.Default));
        Assert.False(_asian.Hangs("日本。", new CellAsianLayout(false, true, true)));
    }
}
