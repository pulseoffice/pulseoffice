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
    public IReadOnlyList<IReadOnlyList<string>> Parse(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? []
            : [.. text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(list => (IReadOnlyList<string>)[.. list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)])
                .Where(items => items.Count > 1)];
}

public sealed class UserSortOrders(ICustomSortOrders builtIn, ISettingsService settings, ISortListText text) : ICustomSortOrders
{
    public IReadOnlyList<CustomSortOrder> For(CultureInfo culture) =>
    [
        .. builtIn.For(culture),
        .. text.Parse(settings.Get<string>(SortListSettings.Lists))
            .Select(items => new CustomSortOrder(string.Join(", ", items.Take(3)) + (items.Count > 3 ? ", …" : string.Empty), items)),
    ];
}

public sealed class UserFillLists(ISettingsService settings, ISortListText text) : PulseOffice.Sheets.Engine.Operations.IFillLists
{
    public IReadOnlyList<IReadOnlyList<string>> Lists() => text.Parse(settings.Get<string>(SortListSettings.Lists));
}
