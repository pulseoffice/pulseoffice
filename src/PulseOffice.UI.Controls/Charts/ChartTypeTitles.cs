using PulseOffice.Charts;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Charts;

public interface IChartTypeTitles
{
    string Name(ChartType type);

    bool FollowsType(string? title, ChartType type);

    string? Retitled(string? title, ChartType from, ChartType to);
}

public sealed class ChartTypeTitles(ITextCatalog texts) : IChartTypeTitles
{
    public string Name(ChartType type)
    {
        var name = type.ToString();
        return texts[$"chart.type.{char.ToLowerInvariant(name[0])}{name[1..]}"];
    }

    public bool FollowsType(string? title, ChartType type) => string.Equals(title, Name(type), StringComparison.Ordinal);

    public string? Retitled(string? title, ChartType from, ChartType to) => FollowsType(title, from) ? Name(to) : title;
}
