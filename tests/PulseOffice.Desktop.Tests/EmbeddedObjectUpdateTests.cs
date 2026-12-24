using System.Text;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Exchange;
using PulseOffice.Formats;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Settings;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI;
using PulseOffice.Sheets.Values;
using PulseOffice.Testing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Embedding;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class EmbeddedObjectUpdateTests : IDisposable
{
    private const int PlainRows = 2;

    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-embedded-" + Guid.NewGuid().ToString("N"));

    public EmbeddedObjectUpdateTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class HeldLauncher : IEmbeddedFileLauncher
    {
        public Action<byte[]>? Saved { get; private set; }

        public Task<OperationResult<bool>> OpenAsync(ReadOnlyMemory<byte> data, string fileName, CancellationToken ct = default) =>
            Task.FromResult(OperationResult<bool>.Ok(true));

        public Task<OperationResult<bool>> EditAsync(ReadOnlyMemory<byte> data, string fileName, Action<byte[]> saved, CancellationToken ct = default)
        {
            Saved = saved;
            return Task.FromResult(OperationResult<bool>.Ok(true));
        }
    }

    [Fact]
    public Task Saving_an_embedded_sheet_redraws_its_picture_in_folio_and_undo_gives_the_old_one_back() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var original = await PastedSheet(suite);
        Assert.True(original.NaturalSize.Height.ToPoints() >= PlainRows * new DataTableStyle().FontSize * 1.9 - 0.1);
        var changed = WithRows(suite, original, PlainRows);

        var folio = suite.Folio;
        var placed = Assert.Single(folio.Document.Objects.All);
        folio.SelectObject(placed.Id);
        var before = placed.Size;
        var launcher = new HeldLauncher();
        await Run(suite, Commands<FolioImageCommands>(suite, launcher).GetCommands(), "folio.object.openPackaged", launcher, changed.Data);
        var updated = Assert.IsType<PackagedObject>(Assert.Single(suite.FolioObjects()));
        Assert.NotEqual(original.Replacement!.Value.ToArray(), updated.Replacement!.Value.ToArray());
        Assert.Equal(before.Width, folio.Document.Objects.All[0].Size.Width);
        Assert.Equal(2, folio.Document.Objects.All[0].Size.Height.Value / (double)before.Height.Value, 2);
        AssertSaved(suite, updated);

        suite.Undo(ModuleKind.Documents);
        Assert.Equal(original.Replacement!.Value.ToArray(), Assert.IsType<PackagedObject>(Assert.Single(suite.FolioObjects())).Replacement!.Value.ToArray());
        Assert.Equal(before, suite.Folio.Document.Objects.All[0].Size);
        suite.Document(ModuleKind.Documents).History.Redo();
        Assert.Equal(updated.Replacement!.Value.ToArray(), Assert.IsType<PackagedObject>(Assert.Single(suite.FolioObjects())).Replacement!.Value.ToArray());
    }, CancellationToken.None);

    [Fact]
    public Task Saving_an_embedded_sheet_redraws_its_picture_in_deck_and_ledger() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var original = await PastedSheet(suite);
        var longer = WithRows(suite, original, PlainRows);
        var launcher = new HeldLauncher();

        suite.PlaceInDeck(original with { Id = "deck" });
        await Run(suite, Commands<DeckImageCommands>(suite, launcher).GetCommands(), "deck.object.openPackaged", launcher, longer.Data);
        Assert.NotEqual(original.Replacement!.Value.ToArray(), Assert.IsType<PackagedObject>(Assert.Single(suite.DeckObjects())).Replacement!.Value.ToArray());

        suite.PlaceInLedger(original with { Id = "ledger" });
        await Run(suite, Commands<LedgerObjectFileCommands>(suite, launcher).GetCommands(), "ledger.object.openPackaged", launcher, longer.Data);
        Assert.NotEqual(original.Replacement!.Value.ToArray(), Assert.IsType<PackagedObject>(Assert.Single(suite.LedgerObjects())).Replacement!.Value.ToArray());
    }, CancellationToken.None);

    private static async Task<PackagedObject> PastedSheet(ExchangeSuite suite)
    {
        var sheet = suite.Sheet;
        for (var row = 0; row < PlainRows; row++)
        {
            sheet[new CellAddress(row, 0)] = new Cell { Value = CellValue.Text("Voce " + row) };
            sheet[new CellAddress(row, 1)] = new Cell { Value = CellValue.Number(row) };
        }
        suite.Ledger.SelectRange(new CellRange(new CellAddress(0, 0), new CellAddress(PlainRows - 1, 1)));
        Assert.True(await suite.Copy(ModuleKind.Sheets));
        Assert.True(await suite.Paste(ModuleKind.Documents, ExchangePasteMode.SheetObject));
        return Assert.IsType<PackagedObject>(Assert.Single(suite.FolioObjects()));
    }

    [Fact]
    public Task Embedded_text_and_slides_get_a_new_picture_too_and_an_object_shown_as_an_icon_stays_one() => _session.Dispatch(async () =>
    {
        await using var suite = await new ExchangeSuiteFactory().Open();
        var updates = suite.Service<IPackagedObjectUpdate>();
        var old = new byte[] { 1, 2, 3 };
        var frame = new DocumentSize(Twip.FromCentimeters(6), Twip.FromCentimeters(4));
        foreach (var (name, data) in new[] { ("testo.odt", Text(suite)), ("diapositive.odp", Slides(suite)) })
        {
            var packaged = new PackagedObject { Id = name, FileName = name, MediaType = "application/octet-stream", Data = old, Replacement = old };
            var update = updates.Update(packaged, frame, data);
            Assert.NotNull(update);
            Assert.Equal(frame, update.Frame);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, update.Content.Replacement!.Value.ToArray()[..4]);
            Assert.False(updates.Update(packaged with { Replacement = null }, frame, data)!.Content.HasReplacement);
            Assert.Null(updates.Update(packaged, frame, old));
        }
    }, CancellationToken.None);

    private static T Commands<T>(ExchangeSuite suite, HeldLauncher launcher) where T : class =>
        ActivatorUtilities.CreateInstance<T>(suite.Service<IServiceProvider>(), launcher);

    private static async Task Run(ExchangeSuite suite, IEnumerable<CommandDefinition> commands, string id, HeldLauncher launcher, ReadOnlyMemory<byte> saved)
    {
        await commands.Single(command => command.Id.Value == id).Execute!(CommandContext.Empty, CancellationToken.None);
        launcher.Saved!(saved.ToArray());
        Dispatcher.UIThread.RunJobs();
    }

    private static PackagedObject WithRows(ExchangeSuite suite, PackagedObject packaged, int added)
    {
        var formats = suite.Service<ISpreadsheetFormatRegistry>();
        var workbook = formats.Read(packaged.FileName, new MemoryStream(packaged.Data.ToArray())).Value!;
        var first = workbook.Sheets[0].LastUsedRow + 1;
        for (var row = first; row < first + added; row++) workbook.Sheets[0][new CellAddress(row, 0)] = new Cell { Value = CellValue.Text("N" + row) };
        using var stream = new MemoryStream();
        Assert.True(formats.WriterFor(packaged.FileName)!.Write(workbook, stream).Succeeded);
        return packaged with { Data = stream.ToArray() };
    }

    private static void AssertSaved(ExchangeSuite suite, PackagedObject updated)
    {
        var formats = suite.Service<ITextDocumentFormatRegistry>();
        foreach (var name in new[] { "saved.odt", "saved.docx" })
        {
            using var stream = new MemoryStream();
            Assert.True(formats.WriterFor(name)!.Write(suite.Folio.Document, stream).Succeeded);
            stream.Position = 0;
            var read = Assert.IsType<PackagedObject>(Assert.IsType<EmbeddedContent>(Assert.Single(formats.Read(name, stream).Value!.Objects.All).Content).Value);
            Assert.Equal(updated.Replacement!.Value.ToArray(), read.Replacement!.Value.ToArray());
            if (name.EndsWith(".odt", StringComparison.Ordinal)) Assert.Equal(Entries(updated.Data), Entries(read.Data));
            else Assert.Equal(updated.Data.ToArray(), read.Data.ToArray());
        }
    }

    private static SortedDictionary<string, string> Entries(ReadOnlyMemory<byte> package)
    {
        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(package.ToArray()), System.IO.Compression.ZipArchiveMode.Read);
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries.Where(entry => entry.FullName != "META-INF/manifest.xml"))
        {
            using var content = entry.Open();
            using var copy = new MemoryStream();
            content.CopyTo(copy);
            entries[entry.FullName] = entry.FullName.EndsWith(".xml", StringComparison.Ordinal)
                ? System.Xml.Linq.XDocument.Load(new MemoryStream(copy.ToArray())).ToString(System.Xml.Linq.SaveOptions.DisableFormatting)
                : Convert.ToBase64String(copy.ToArray());
        }
        return entries;
    }

    private static byte[] Text(ExchangeSuite suite)
    {
        using var stream = new MemoryStream();
        Assert.True(suite.Service<ITextDocumentFormatRegistry>().WriterFor("testo.odt")!.Write(suite.Folio.Document, stream).Succeeded);
        return stream.ToArray();
    }

    private static byte[] Slides(ExchangeSuite suite)
    {
        using var stream = new MemoryStream();
        Assert.True(suite.Service<IPresentationFormatRegistry>().WriterFor("diapositive.odp")!.Write(suite.Deck.Deck, stream).Succeeded);
        return stream.ToArray();
    }
}
