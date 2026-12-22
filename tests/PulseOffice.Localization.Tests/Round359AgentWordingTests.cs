using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round359AgentWordingTests
{
    private static readonly Regex OtherAbbreviation = new(@"\bIA\b", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [Fact]
    public void Italian_texts_call_the_agent_an_ai_agent_everywhere()
    {
        var catalog = new TextCatalog(UiLanguage.Italian);
        var drifting = catalog.KeysIn(UiLanguage.Italian).Where(key => OtherAbbreviation.IsMatch(catalog[key])).ToList();
        Assert.Empty(drifting);
    }
}
