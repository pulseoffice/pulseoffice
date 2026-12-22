using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Sheets.UI.LedgerViewParts;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round357StatusAggregateSettingsTests
{
    [Fact]
    public void Each_status_bar_total_is_its_own_check_box_and_toggling_flips_only_it()
    {
        var settings = new SettingsService([new StatusAggregateSettings()], [new InMemorySettingsStore(SettingScope.User)], new TextCatalog(UiLanguage.English), NullLogger<SettingsService>.Instance);
        var aggregates = new SettingsStatusAggregates(settings);

        Assert.All(new StatusAggregateSettings().GetSettings(), definition => Assert.Equal(SettingKind.Boolean, definition.Kind));
        Assert.Equal(StatusAggregateSettings.Default, aggregates.Shown);

        aggregates.Toggle(StatusAggregate.Maximum);

        Assert.True(settings.Get<bool>("ledger.status.aggregates.maximum"));
        Assert.Equal(StatusAggregateSettings.Default | StatusAggregate.Maximum, aggregates.Shown);
    }
}
