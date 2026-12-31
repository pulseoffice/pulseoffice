using System.Globalization;
using PulseOffice.Foundation.Modules;
using PulseOffice.Settings;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed class SortListSettings : ISettingsProvider
{
    public const string Lists = "ledger.sort.customLists";

    public IEnumerable<SettingDefinition> GetSettings() =>
    [
        new()
        {
            Key = Lists,
            Kind = SettingKind.Text,
            DefaultValue = string.Empty,
            Category = "documents/spreadsheets",
            Module = ModuleKind.Sheets,
            Keywords = ["sort", "custom list", "order", "spreadsheet"],
        },
    ];
}

public interface ISortListText
{
    IReadOnlyList<IReadOnlyList<string>> Parse(string? text);
}

public sealed class SortListText : ISortListText
{
    private readonly PulseOffice.Foundation.Text.ListText _lists = new();

    public IReadOnlyList<IReadOnlyList<string>> Parse(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : [.. _lists.BySemicolons(text)
                .Select(list => (IReadOnlyList<string>)_lists.ByCommas(list))
                .Where(items => items.Count > 1)];
}

public interface ISortListStore
{
    IReadOnlyList<CustomSortOrder> Add(string text);
}

public sealed class SortListStore(ISettingsService settings, ISortListText text) : ISortListStore
{
    public IReadOnlyList<CustomSortOrder> Add(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var added = text.Parse(typed);
        if (added.Count == 0) return [];
        var kept = text.Parse(settings.Get<string>(SortListSettings.Lists));
        var fresh = added.Where(items => !kept.Any(list => list.SequenceEqual(items, StringComparer.CurrentCultureIgnoreCase))).ToList();
        if (fresh.Count > 0) settings.Set(SortListSettings.Lists, string.Join("; ", kept.Concat(fresh).Select(items => string.Join(", ", items))));
        return [.. added.Select(CustomSortOrder.Of)];
    }
}

public sealed class UserSortOrders(ICustomSortOrders builtIn, ISettingsService settings, ISortListText text) : ICustomSortOrders
{
    public IReadOnlyList<CustomSortOrder> For(CultureInfo culture) =>
    [
        .. builtIn.For(culture),
        .. text.Parse(settings.Get<string>(SortListSettings.Lists))
            .Select(CustomSortOrder.Of),
    ];
}

public sealed class UserFillLists(ISettingsService settings, ISortListText text) : PulseOffice.Sheets.Engine.Operations.IFillLists
{
    public IReadOnlyList<IReadOnlyList<string>> Lists() => text.Parse(settings.Get<string>(SortListSettings.Lists));
}
