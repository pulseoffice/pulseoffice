using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Text.Spelling.Dictionaries;
using PulseOffice.Text.Spelling.Hunspell;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class BundledHyphenationTests
{
    private static readonly string Bundled = Path.Combine(AppContext.BaseDirectory, "dictionaries");

    private sealed class NoSystemFolders : ISystemDictionaryDirectories
    {
        public IReadOnlyList<string> Directories => [];
    }

    [Fact]
    public void The_five_interface_languages_ship_hyphenation_patterns_with_their_licences()
    {
        var folder = Path.Combine(Bundled, "hyphenation");
        foreach (var code in new[] { "en_US", "it_IT", "de_DE", "es_ES", "fr_FR" })
        {
            Assert.True(File.Exists(Path.Combine(folder, $"hyph_{code}.dic")));
            Assert.True(File.Exists(Path.Combine(folder, $"LICENSE-{code}")));
        }
        Assert.True(File.Exists(Path.Combine(folder, "NOTICE")));
    }

    [Fact]
    public void Bundled_patterns_hyphenate_without_system_dictionaries()
    {
        var provider = new FileHyphenationProvider(
            new DictionaryLocations(Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-no-user-hyphenation"), new NoSystemFolders(), Bundled),
            NullLogger<FileHyphenationProvider>.Instance, new DeclaredEncodingText(), new DictionaryChanges());

        Assert.NotEmpty(provider.For(LanguageTag.Parse("it-IT"))!.Positions("calcolatrice"));
        Assert.NotEmpty(provider.For(LanguageTag.Parse("de-DE"))!.Positions("Sprachwissenschaft"));
    }
}
