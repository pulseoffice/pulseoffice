using System.Text.RegularExpressions;
using PulseOffice.Sheets;

namespace PulseOffice.Formats;

public sealed partial class SheetObjectNames
{
    public IReadOnlyDictionary<string, string> Visible(IReadOnlyCollection<PlacedObject> objects)
    {
        var taken = new HashSet<string>(objects.Select(placed => placed.Id), StringComparer.Ordinal);
        var visible = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var placed in objects)
        {
            if (placed.Content.Name is not { Length: > 0 } name || name == placed.Id || !taken.Add(name)) continue;
            visible[placed.Id] = name;
        }
        return visible;
    }

    public PlacedObject Restore(PlacedObject placed) =>
        placed.Content.Name is null && placed.Id is { Length: > 0 } id && !Generated().IsMatch(id)
            ? placed with { Content = placed.Content with { Name = id } }
            : placed;

    [GeneratedRegex(@"^([0-9a-fA-F]{32}|(shape|image|picture|fontwork|chart|object|control|formula|group|media)?\d+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Generated();
}
