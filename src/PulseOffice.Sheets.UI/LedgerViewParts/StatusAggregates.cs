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
    public StatusAggregate Shown => StatusAggregateSettings.All
        .Where(aggregate => settings.Get<bool>(StatusAggregateSettings.KeyOf(aggregate)))
        .Aggregate(StatusAggregate.None, (shown, aggregate) => shown | aggregate);

    public void Toggle(StatusAggregate aggregate)
    {
        foreach (var single in StatusAggregateSettings.All.Where(single => aggregate.HasFlag(single)))
        {
            var key = StatusAggregateSettings.KeyOf(single);
            settings.Set(key, !settings.Get<bool>(key));
        }
    }
}

public sealed class StatusAggregateSettings : ISettingsProvider
{
    public const string KeyPrefix = "ledger.status.aggregates.";

    public const StatusAggregate Default = StatusAggregate.Average | StatusAggregate.Count | StatusAggregate.Sum;

    public static readonly IReadOnlyList<StatusAggregate> All =
        [StatusAggregate.Average, StatusAggregate.Count, StatusAggregate.NumericalCount, StatusAggregate.Minimum, StatusAggregate.Maximum, StatusAggregate.Sum];

    public static string KeyOf(StatusAggregate aggregate) =>
        KeyPrefix + char.ToLowerInvariant(aggregate.ToString()[0]) + aggregate.ToString()[1..];

    public IEnumerable<SettingDefinition> GetSettings() =>
        All.Select(aggregate => new SettingDefinition
        {
            Key = KeyOf(aggregate),
            Kind = SettingKind.Boolean,
            DefaultValue = Default.HasFlag(aggregate),
            Category = "documents/spreadsheets",
            Module = ModuleKind.Sheets,
            IsAdvanced = true,
        });
}
