using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Foundation.Modules;
using PulseOffice.Printing;
using PulseOffice.Settings;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round349ShellTests
{
    [Fact]
    public void A_recovery_snapshot_is_written_without_its_computed_file_names()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new RecoverySnapshot("abc", ModuleKind.Documents, "Doc", null, DateTimeOffset.UnixEpoch));

        Assert.DoesNotContain("DataFileName", json, StringComparison.Ordinal);
    }

    [Fact]
    public void A_template_saved_outside_the_templates_folder_is_listed_from_the_recent_documents()
    {
        var home = PulseOffice.Testing.TestTemp.CreateFolder("r349-").FullName;
        try
        {
            var saved = Path.Combine(home, "Letter.ott");
            File.WriteAllText(saved, "x");
            var recent = new Recent([new RecentDocument(saved, "Letter.ott", DateTimeOffset.UnixEpoch), new RecentDocument(Path.Combine(home, "plain.odt"), "plain.odt", DateTimeOffset.UnixEpoch)]);
            var library = new TemplateLibrary(new Catalog(), new Paths(home), recent, new BuiltInTemplates(new BuiltInTemplateFolder(Path.Combine(home, "no-built-ins")), new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English)), NullLogger<TemplateLibrary>.Instance);

            var entry = Assert.Single(library.Entries());

            Assert.Equal(saved, entry.Path);
        }
        finally
        {
            Directory.Delete(home, recursive: true);
        }
    }

    private sealed class Recent(IReadOnlyList<RecentDocument> items) : IRecentDocuments
    {
        public IReadOnlyList<RecentDocument> Items => items;

        public void Remember(string path, string name)
        {
        }

        public void Forget(string path)
        {
        }

        public void Clear()
        {
        }

        public event EventHandler? Changed
        {
            add { }
            remove { }
        }
    }

    private sealed class Paths(string home) : IUserDataPaths
    {
        public string ConfigurationDirectory => Path.Combine(home, "config");

        public string CacheDirectory => Path.Combine(home, "cache");

        public string SettingsFile => Configuration("settings.json");

        public string RecoveryDirectory => Path.Combine(CacheDirectory, "recovery");

        public string Configuration(string name) => Path.Combine(ConfigurationDirectory, name);
    }

    private sealed class Catalog : IDocumentOperationsCatalog
    {
        public IReadOnlyList<IDocumentOperations> All { get; } = [new Operations()];

        public IDocumentOperations? For(OpenDocument? document) => All[0];
    }

    private sealed class Operations : IDocumentOperations
    {
        public ModuleKind Module => ModuleKind.Documents;
        public string NativeExtension => "odt";
        public string OfficeExtension => "docx";
        public string TemplateExtension => "ott";
        public string? OfficeTemplateExtension => null;
        public string SuggestedName(OpenDocument document) => "Doc";
        public IPrintableDocument? BuildPrintable(OpenDocument document) => null;
        public PulseOffice.Document.Metadata.DocumentProperties? Properties(OpenDocument document) => null;
        public bool WriteTo(OpenDocument document, string path) => false;
        public bool WriteTo(OpenDocument document, string path, Stream destination) => false;
        public string? RenderHtml(OpenDocument document) => null;
        public PulseOffice.Document.Versions.DocumentVersionCollection? Versions(OpenDocument document) => null;
    }
}
