using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class Round361DeckEditIconTests
{
    [Theory]
    [InlineData("cut")]
    [InlineData("copy")]
    [InlineData("paste")]
    public void Deck_clipboard_commands_have_the_icons_of_the_other_modules(string command)
    {
        var deck = new DeckIcons();
        Assert.True(deck.Contains($"deck.clipboard.{command}"));
        Assert.Equal(new FolioIcons().Find($"folio.clipboard.{command}"), deck.Find($"deck.clipboard.{command}"));
    }
}
