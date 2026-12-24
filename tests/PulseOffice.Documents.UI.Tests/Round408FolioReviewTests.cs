using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round408FolioReviewTests
{
    private static readonly CommandContext Context = new(ModuleKind.Documents, SelectionKind.None, DocumentState.DocumentOpen);

    private static readonly DocxComposer Composer = new(new DirectFormatting(), new DefaultStyleSheetFactory());

    private static FolioReviewSource Source(FolioScene scene)
    {
        var context = scene.Services.GetRequiredService<IActiveFolioContext>();
        context.Attach(new FolioTarget(scene.Editor, () => default!, _ => { }, () => 1, () => Task.CompletedTask, () => Task.CompletedTask, () => Task.CompletedTask));
        return scene.Services.GetRequiredService<FolioReviewSource>();
    }

    [Fact]
    public Task Resolving_a_comment_and_its_reply_together_resolves_the_thread_once() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        scene.Editor.SelectAll();
        scene.Editor.Apply((documents, range) => documents.AddComment(scene.Document, scene.History, range, "Anna", DateTimeOffset.Now, "Domanda"), scene.Editor.Selection);
        var source = Source(scene);
        source.Reply(source.Comments.Single().Id, "Risposta");
        var both = source.Comments.Select(item => item.Id).ToList();

        source.ToggleResolved(both);
        Assert.All(scene.Document.Comments.All, comment => Assert.True(comment.Resolved));

        source.ToggleResolved(both);
        Assert.All(scene.Document.Comments.All, comment => Assert.False(comment.Resolved));

        scene.History.Undo();
        Dispatcher.UIThread.RunJobs();
        Assert.All(scene.Document.Comments.All, comment => Assert.True(comment.Resolved));
    }, CancellationToken.None);

    [Fact]
    public void Inserted_paragraph_marks_of_an_inserted_row_close_inside_their_own_cells()
    {
        const string date = "w:date=\"2026-12-01T10:00:00Z\"";
        string Cell(int id, string text) =>
            $"<w:tc><w:p><w:pPr><w:rPr><w:ins w:id=\"{id}\" w:author=\"Anna\" {date}/></w:rPr></w:pPr><w:ins w:id=\"{id + 1}\" w:author=\"Anna\" {date}><w:r><w:t>{text}</w:t></w:r></w:ins></w:p></w:tc>";
        var body = "<w:tbl><w:tblGrid><w:gridCol/><w:gridCol/></w:tblGrid>"
            + "<w:tr><w:tc><w:p><w:r><w:t>A1</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>B1</w:t></w:r></w:p></w:tc></w:tr>"
            + $"<w:tr><w:trPr><w:ins w:id=\"3\" w:author=\"Anna\" {date}/></w:trPr>{Cell(4, "A2new")}{Cell(6, "B2new")}</w:tr>"
            + "<w:tr><w:tc><w:p><w:r><w:t>A3</w:t></w:r></w:p></w:tc><w:tc><w:p><w:r><w:t>B3</w:t></w:r></w:p></w:tc></w:tr></w:tbl><w:p/>";
        using var docx = new MemoryStream();
        using (var archive = new ZipArchive(docx, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.UTF8);
                writer.Write(xml);
            }
            Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"r1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
            Add("word/document.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>{body}<w:sectPr/></w:body></w:document>");
        }
        docx.Position = 0;
        var document = Composer.Reader(DocxFlavour.Document).Read(docx).Value!;

        using var odt = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, odt).Succeeded);
        odt.Position = 0;
        using var package = new ZipArchive(odt, ZipArchiveMode.Read);
        XDocument content;
        using (var input = package.GetEntry("content.xml")!.Open()) content = XDocument.Load(input);
        XNamespace text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
        XNamespace table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
        HashSet<string> Ids(XElement cell, string edge) => [.. cell.Descendants(text + edge).Select(mark => (string)mark.Attribute(text + "change-id")!)];

        var cells = content.Descendants(table + "table-cell").ToList();
        Assert.All(cells, cell => Assert.Equal(Ids(cell, "change-start"), Ids(cell, "change-end")));
        Assert.Equal(2, cells.Count(cell => Ids(cell, "change-start").Count > 0));
    }

    private sealed class AnsweringForms(IReadOnlyDictionary<string, object> answer) : IFolioForms
    {
        public Task<IReadOnlyDictionary<string, object>?> AskAsync(string titleKey, string explanationKey, IReadOnlyList<FormField> fields, CancellationToken ct, double width = 460) =>
            Task.FromResult<IReadOnlyDictionary<string, object>?>(answer);
    }

    private static CommandDefinition ProtectChanges(FolioScene scene, bool protect, string password)
    {
        var services = scene.Services;
        return new FolioReviewCommands(
                services.GetRequiredService<IActiveFolioContext>(), new AnsweringForms(new Dictionary<string, object> { ["protected"] = protect, ["password"] = password }), null!, null!, null!, null!, null!,
                services.GetRequiredService<IProtectionKeys>(), services.GetRequiredService<IEditGuard>(), null!, null!, null!, null!, null!, null!, null!, null!,
                null!, System.Reflection.DispatchProxy.Create<PulseOffice.UI.Controls.Services.IStatusBarService, FolioProtectionOutsideHistoryTests.Silent>(),
                services.GetRequiredService<PulseOffice.Localization.ITextCatalog>(), null!, null!)
            .GetCommands().Single(command => command.Id.Value == "folio.changes.protect");
    }

    [Fact]
    public Task Recording_protection_read_back_from_docx_is_shown_and_removed_by_its_own_command() => FolioScene.Session.Dispatch(() =>
    {
        var keys = new FolioScene().Services.GetRequiredService<IProtectionKeys>();
        var written = new FolioScene();
        written.Document.Changes.ProtectionKey = keys.Digest("pw");
        written.Document.Changes.WordProtectionKey = keys.WordKey("pw");
        using var stream = new MemoryStream();
        Assert.True(Composer.Writer(DocxFlavour.Document).Write(written.Document, stream).Succeeded);
        stream.Position = 0;
        var read = Composer.Reader(DocxFlavour.Document).Read(stream).Value!;
        var scene = new FolioScene(document =>
        {
            document.Protection = read.Protection;
            document.Changes.IsRecording = read.Changes.IsRecording;
        });
        var guard = scene.Services.GetRequiredService<IEditGuard>();
        Assert.True(guard.ForcesRecording(scene.Document));

        ProtectChanges(scene, false, "wrong").Execute(Context, CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(guard.ForcesRecording(scene.Document));

        ProtectChanges(scene, false, "pw").Execute(Context, CancellationToken.None).GetAwaiter().GetResult();
        Assert.False(guard.ForcesRecording(scene.Document));
    }, CancellationToken.None);
}
