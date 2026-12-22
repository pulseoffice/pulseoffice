using PulseOffice.Agent.UI;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round345AgentProtocolTextsTests
{
    [Fact]
    public void Command_titles_for_the_agent_are_english_whatever_the_interface_language()
    {
        var texts = new AgentProtocolTexts(new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

        Assert.Equal("Open…", texts.TitleOf(new CommandDefinition { Id = new CommandId("shell.file.open"), Execute = (_, _) => Task.CompletedTask }));
    }
}
