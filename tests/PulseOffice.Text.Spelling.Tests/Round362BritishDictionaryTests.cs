using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Text.Spelling.Hunspell;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class Round362BritishDictionaryTests
{
    private sealed class NoSystemFolders : ISystemDictionaryDirectories
    {
        public IReadOnlyList<string> Directories => [];
    }

    [Fact]
    public void British_English_has_its_own_bundled_dictionary()
    {
        var locations = new DictionaryLocations(Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-no-user-dictionaries"), new NoSystemFolders(), Path.Combine(AppContext.BaseDirectory, "dictionaries"));
        var provider = new HunspellDictionaryProvider(locations, NullLogger<HunspellDictionaryProvider>.Instance, new PulseOffice.Text.Spelling.Dictionaries.DictionaryChanges());

        var british = provider.For(LanguageTag.Parse("en-GB"))!;

        Assert.Equal("en-GB", british.Language.Canonical);
        Assert.True(british.Check("colour"));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "dictionaries", "LICENSE-en_GB")));
    }
}
