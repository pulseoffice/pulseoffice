using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.UI.Controls.Spelling;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class AutoSpellSettingTests
{
    [Fact]
    public void Turning_automatic_spelling_off_is_kept_in_the_user_settings()
    {
        var store = new InMemorySettingsStore(SettingScope.User);
        var texts = new TextCatalog(UiLanguage.English);
        var first = new SettingsAutoSpell(new SettingsService([new AutoSpellSettingDefinitions()], [store], texts, NullLogger<SettingsService>.Instance));
        var changes = 0;
        first.Changed += (_, _) => changes++;

        Assert.True(first.Enabled);
        first.Enabled = false;

        Assert.Equal(1, changes);
        var reopened = new SettingsAutoSpell(new SettingsService([new AutoSpellSettingDefinitions()], [store], texts, NullLogger<SettingsService>.Instance));
        Assert.False(reopened.Enabled);
    }
}
