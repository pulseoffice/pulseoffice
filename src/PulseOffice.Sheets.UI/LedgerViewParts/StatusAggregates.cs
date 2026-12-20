using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

[Flags]
public enum StatusAggregate
{
    None = 0,
    Average = 1,
    Count = 2,
    NumericalCount = 4,
    Minimum = 8,
    Maximum = 16,
    Sum = 32,
}

public interface IStatusAggregates
{
    StatusAggregate Shown { get; }

    void Toggle(StatusAggregate aggregate);
}

public sealed class FixedStatusAggregates : IStatusAggregates
{
    public StatusAggregate Shown { get; private set; } = StatusAggregateSettings.Default;

    public void Toggle(StatusAggregate aggregate) => Shown ^= aggregate;
}

public sealed class SettingsStatusAggregates(ISettingsService settings) : IStatusAggregates
{
    public StatusAggregate Shown => (StatusAggregate)settings.Get<int>(StatusAggregateSettings.Key);

    public void Toggle(StatusAggregate aggregate) => settings.Set(StatusAggregateSettings.Key, (int)(Shown ^ aggregate));
}

public sealed class StatusAggregateSettings : ISettingsProvider
{
    public const string Key = "ledger.status.aggregates";

    public const StatusAggregate Default = StatusAggregate.Average | StatusAggregate.Count | StatusAggregate.Sum;

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = Key,
            Kind = SettingKind.Integer,
            DefaultValue = (int)Default,
            Minimum = 0,
            Maximum = 63,
            Category = "documents/spreadsheets",
            Module = ModuleKind.Sheets,
            IsAdvanced = true,
            Keywords = ["status", "sum", "average", "count", "minimum", "maximum"],
        },
    ];
}
