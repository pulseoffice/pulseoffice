using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Text.Spelling.Hunspell;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class BundledDictionariesTests
{
    private sealed class NoSystemFolders : ISystemDictionaryDirectories
    {
        public IReadOnlyList<string> Directories => [];
    }

    [Fact]
    public void The_five_interface_languages_ship_with_the_app_and_suggest_corrections()
    {
        var locations = new DictionaryLocations(Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-no-user-dictionaries"), new NoSystemFolders(), Path.Combine(AppContext.BaseDirectory, "dictionaries"));
        var provider = new HunspellDictionaryProvider(locations, NullLogger<HunspellDictionaryProvider>.Instance, new PulseOffice.Text.Spelling.Dictionaries.DictionaryChanges());

        foreach (var language in new[] { "en", "it", "de", "es", "fr" })
            Assert.Contains(provider.Available, tag => tag.Canonical.StartsWith(language, StringComparison.OrdinalIgnoreCase));
        var english = provider.For(LanguageTag.Parse("en-US"))!;
        Assert.False(english.Check("speling"));
        Assert.Contains("spelling", english.Suggest("speling"));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "dictionaries", "NOTICE")));
    }
}
