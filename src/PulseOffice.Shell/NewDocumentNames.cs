namespace PulseOffice.Shell;

public interface INewDocumentNames
{
    string Next(string brand);
}

public sealed class NewDocumentNames(IShellWindowFocus windows) : INewDocumentNames
{
    private readonly Dictionary<string, int> _last = new(StringComparer.Ordinal);

    public string Next(string brand)
    {
        ArgumentException.ThrowIfNullOrEmpty(brand);

        var inUse = windows.Scopes
            .SelectMany(scope => scope.Workspace.Documents)
            .Select(document => document.Title)
            .ToHashSet(StringComparer.CurrentCultureIgnoreCase);

        var number = _last.GetValueOrDefault(brand);
        string name;
        do name = $"{brand}{++number}";
        while (inUse.Contains(name));

        _last[brand] = number;
        return name;
    }
}
