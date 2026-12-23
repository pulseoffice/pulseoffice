using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Text.Spelling.Dictionaries;
using PulseOffice.Text.Spelling.Hunspell;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class BundledThesauriTests
{
    private static readonly string Bundled = Path.Combine(AppContext.BaseDirectory, "dictionaries");

    private sealed class Folders(params string[] directories) : ISystemDictionaryDirectories
    {
        public IReadOnlyList<string> Directories => directories;
    }

    private static IThesaurusProvider Provider(params string[] system) =>
        new FileThesaurusProvider(new DictionaryLocations(Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-no-user-thesauri"), new Folders(system), Bundled),
            NullLogger<FileThesaurusProvider>.Instance, new DeclaredEncodingText(), new DictionaryChanges());

    [Fact]
    public void The_five_interface_languages_ship_compressed_thesauri_with_their_licences()
    {
        var folder = Path.Combine(Bundled, "thesauri");
        foreach (var code in new[] { "en_US", "it_IT", "de_DE", "es_ES", "fr_FR" })
        {
            Assert.True(File.Exists(Path.Combine(folder, $"th_{code}_v2.dat.gz")));
            Assert.True(File.Exists(Path.Combine(folder, $"LICENSE-{code}")));
        }
        Assert.True(File.Exists(Path.Combine(folder, "NOTICE")));
    }

    [Fact]
    public async Task A_bundled_compressed_thesaurus_is_read_off_the_calling_thread()
    {
        var book = await Provider().ForAsync(LanguageTag.Parse("it-IT"), TestContext.Current.CancellationToken);

        Assert.NotEmpty(book!.Lookup("casa"));
    }

    [Fact]
    public void A_system_thesaurus_wins_over_the_bundled_one()
    {
        var system = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-system-thesaurus").FullName;
        File.WriteAllLines(Path.Combine(system, "th_it_IT_v2.dat"), ["UTF-8", "casa|1", "(s.)|dimora"]);

        var book = Provider(system).For(LanguageTag.Parse("it-IT"))!;

        Assert.Equal(["dimora"], book.Lookup("casa").Single().Synonyms);
    }
}
