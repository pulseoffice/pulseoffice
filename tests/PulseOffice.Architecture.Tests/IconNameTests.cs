using System.Text.RegularExpressions;
using PulseOffice.UI.Icons;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class IconNameTests
{
    private readonly Regex _lookup = new("(?:[Ii]cons\\??\\.Find\\(|IconKey = )\"(?<key>[^\"]+)\"(?!\\s*\\+)", RegexOptions.CultureInvariant);

    [Fact]
    public void Every_icon_asked_for_by_name_exists()
    {
        var known = typeof(IIconCatalog).Assembly.GetTypes()
            .Where(type => type is { IsAbstract: false } && typeof(IIconCatalog).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) is not null)
            .Select(type => (IIconCatalog)Activator.CreateInstance(type)!)
            .ToList();
        var asked = Sources().EnumerateFiles("*.cs", SearchOption.AllDirectories)
            .Where(file => !file.FullName.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => _lookup.Matches(File.ReadAllText(file.FullName)).Select(match => (file.Name, Key: match.Groups["key"].Value)))
            .ToList();

        Assert.NotEmpty(asked);
        Assert.Empty(asked.Where(lookup => !known.Any(catalog => catalog.Contains(lookup.Key))).Select(lookup => $"{lookup.Name}: {lookup.Key}"));
    }

    private static DirectoryInfo Sources()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return new DirectoryInfo(Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx"), "src"));
    }
}
