using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed partial class Round373UnavailableReasonTests
{
    [GeneratedRegex("\"(palette\\.unavailable\\.[A-Za-z]+)\"")]
    private static partial Regex ReasonKey();

    [Theory]
    [InlineData("PulseOffice.Sheets.UI")]
    [InlineData("PulseOffice.Presentations.UI")]
    public void Ledger_and_deck_explain_why_a_command_is_unavailable_in_every_language(string project)
    {
        var root = Root();
        var keys = Directory.EnumerateFiles(Path.Combine(root, "src", project), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => ReasonKey().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(keys);
        foreach (var language in Directory.EnumerateFiles(Path.Combine(root, "src", "PulseOffice.Localization", "Resources"), "*.json").Select(file => Path.GetFileNameWithoutExtension(file)))
        {
            using var texts = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "PulseOffice.Localization", "Resources", language + ".json")));
            Assert.All(keys, key => Assert.True(texts.RootElement.TryGetProperty(key, out _), $"{language}: {key}"));
        }
    }

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("PulseOffice.slnx");
    }
}
