using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Scripting;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioFacadeContractTests
{
    private sealed record Fixture(FolioScene Scene, FolioFacade Doc)
    {
        public ParagraphBlock First => Scene.Document.Body.Blocks.OfType<ParagraphBlock>().First();

        public void ReadOnly(Action write)
        {
            Scene.ReadOnly = true;
            Assert.Equal("The document is read-only.", Assert.Throws<InvalidOperationException>(write).Message);
            Scene.ReadOnly = false;
        }

        public void AddLinkedPicture() => AddObject(new PulseOffice.Drawing.Assets.VectorGraphicObject
        {
            Id = "immagine",
            Asset = new PulseOffice.Drawing.Assets.VectorAsset { Id = "immagine", Name = "Q1", SourceKind = PulseOffice.Drawing.Assets.VectorSourceKind.InlineSvg, SvgContent = "<svg xmlns=\"http://www.w3.org/2000/svg\"/>" },
            RangeLink = new PulseOffice.Document.Embedding.SheetRangeLink("/books/a.ods", "Q1", "A1:B2"),
        });

        public void AddShape() => AddObject( new PulseOffice.Drawing.Shapes.ShapeObject { Id = "forma", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle, Text = "dentro" });

        private void AddObject(PulseOffice.Document.Embedding.EmbeddedObject content)
        {
            var item = new PulseOffice.Documents.Objects.AnchoredObject("o1", new PulseOffice.Documents.Objects.ParagraphAnchor(First.Id),
                new PulseOffice.Documents.Objects.EmbeddedContent(content), new PulseOffice.Foundation.Units.DocumentSize(PulseOffice.Foundation.Units.Twip.FromCentimeters(4), PulseOffice.Foundation.Units.Twip.FromCentimeters(2)));
            Scene.Editor.Change(() => Scene.Editor.Services.Editor.InsertObject(Scene.Document, Scene.History, item, new PulseOffice.Documents.Editing.DocumentPosition(First.Id, 0)));
        }
    }

    private readonly IReadOnlyDictionary<string, Action<Fixture>> Cases = new Dictionary<string, Action<Fixture>>
    {
        ["Name"] = f => Assert.Equal(string.Empty, f.Doc.Name),
        ["Text"] = f =>
        {
            f.Doc.AppendParagraph("uno");
            f.Doc.AppendParagraph("due");
            Assert.Equal("uno\ndue", f.Doc.Text);
        },
        ["ParagraphCount"] = f =>
        {
            f.Doc.AppendParagraph("uno");
            f.Doc.AppendParagraph("due");
            Assert.Equal(2, f.Doc.ParagraphCount);
        },
        ["WordCount"] = f =>
        {
            f.Doc.AppendParagraph("uno due tre");
            Assert.Equal(3, f.Doc.WordCount);
        },
        ["TableCount"] = f =>
        {
            f.Doc.InsertTable(2, 2);
            Assert.Equal(1, f.Doc.TableCount);
        },
        ["MacroCount"] = f => Assert.Equal(f.Scene.Document.Macros.All.Count, f.Doc.MacroCount),
        ["SelectedText"] = f =>
        {
            f.Doc.AppendParagraph("ciao mondo");
            f.Doc.Select(1, 0, 4);
            Assert.Equal("ciao", f.Doc.SelectedText);
        },
        ["TrackChanges"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            Assert.True(f.Doc.TrackChanges);
        },
        ["ChangeCount"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            Assert.True(f.Doc.ChangeCount > 0);
        },
        ["Paragraph"] = f =>
        {
            f.Doc.AppendParagraph("primo");
            Assert.Equal("primo", f.Doc.Paragraph(1));
            Assert.Contains("the document has 1 paragraph,", Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Paragraph(2)).Message);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Paragraph(0));
            Assert.Throws<ArgumentException>(() => f.Doc.Paragraph(double.NaN));
        },
        ["SetParagraph"] = f =>
        {
            Assert.True(f.Doc.SetParagraph(1, "nuovo"));
            Assert.Equal("nuovo", f.First.Text);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.SetParagraph(5, "fuori"));
            f.ReadOnly(() => f.Doc.SetParagraph(1, "bloccato"));
            Assert.Equal("nuovo", f.First.Text);
        },
        ["AppendParagraph"] = f =>
        {
            Assert.Equal(1, f.Doc.AppendParagraph("primo"));
            Assert.Equal(2, f.Doc.AppendParagraph("secondo"));
            f.ReadOnly(() => f.Doc.AppendParagraph("terzo"));
            Assert.Equal(2, f.Doc.ParagraphCount);
        },
        ["InsertText"] = f =>
        {
            Assert.True(f.Doc.InsertText("ciao"));
            Assert.Equal("ciao", f.First.Text);
            Assert.Throws<ArgumentException>(() => f.Doc.InsertText(string.Empty));
            f.ReadOnly(() => f.Doc.InsertText("bloccato"));
        },
        ["Style"] = f =>
        {
            f.Doc.SetStyle(1, "Heading 1");
            Assert.Equal("Heading 1", f.Doc.Style(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Style(3));
        },
        ["SetStyle"] = f =>
        {
            Assert.True(f.Doc.SetStyle(1, "Heading 1"));
            Assert.Equal("Heading 1", f.First.StyleName);
            Assert.Contains("Heading 1", Assert.Throws<ArgumentException>(() => f.Doc.SetStyle(1, "Nessuno")).Message);
            Assert.Throws<ArgumentException>(() => f.Doc.SetStyle(1, string.Empty));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.SetStyle(9, "Heading 1"));
            f.ReadOnly(() => f.Doc.SetStyle(1, "Heading 2"));
        },
        ["Styles"] = f => Assert.Contains("Heading 1", f.Doc.Styles()),
        ["Bold"] = f =>
        {
            f.Doc.AppendParagraph("forte");
            Assert.True(f.Doc.Bold(1, true));
            Assert.All(f.First.Content.Runs, run => Assert.True(run.Bold));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Bold(2, true));
            f.ReadOnly(() => f.Doc.Bold(1, false));
        },
        ["Italic"] = f =>
        {
            f.Doc.AppendParagraph("obliquo");
            Assert.True(f.Doc.Italic(1, true));
            Assert.All(f.First.Content.Runs, run => Assert.True(run.Italic));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Italic(2, true));
            f.ReadOnly(() => f.Doc.Italic(1, false));
        },
        ["SelectParagraph"] = f =>
        {
            f.Doc.AppendParagraph("tutto");
            Assert.True(f.Doc.SelectParagraph(1));
            Assert.Equal("tutto", f.Doc.SelectedText);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.SelectParagraph(2));
        },
        ["Select"] = f =>
        {
            f.Doc.AppendParagraph("ciao mondo");
            Assert.True(f.Doc.Select(1, 5, 10));
            Assert.Equal("mondo", f.Doc.SelectedText);
            Assert.Contains("10 characters", Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Select(1, 0, 11)).Message);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Select(1, 6, 2));
            Assert.Throws<ArgumentException>(() => f.Doc.Select(1, double.NaN, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Select(2, 0, 1));
        },
        ["Find"] = f =>
        {
            f.Doc.AppendParagraph("Gatto e gatto");
            Assert.Equal(2, f.Doc.Find("gatto"));
            Assert.Equal(1, f.Doc.Find("gatto", matchCase: true));
            Assert.Equal(0, f.Doc.Find("cane"));
            Assert.Throws<ArgumentException>(() => f.Doc.Find(string.Empty));
        },
        ["Replace"] = f =>
        {
            f.Doc.AppendParagraph("gatto e gatto");
            Assert.Equal(2, f.Doc.Replace("gatto", "topo"));
            Assert.Equal("topo e topo", f.First.Text);
            Assert.Equal(0, f.Doc.Replace("cane", "lupo"));
            Assert.Equal(0, f.Doc.Replace("TOPO", "ratto", matchCase: true));
            Assert.Equal(2, f.Doc.Replace("TOPO", "topo"));
            Assert.Throws<ArgumentException>(() => f.Doc.Replace(string.Empty, "x"));
            f.ReadOnly(() => f.Doc.Replace("topo", "ratto"));
            Assert.Equal("topo e topo", f.First.Text);
        },
        ["InsertTable"] = f =>
        {
            Assert.True(f.Doc.InsertTable(2, 3));
            Assert.Equal(1, f.Doc.TableCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.InsertTable(0, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.InsertTable(2, 65));
            Assert.Throws<ArgumentException>(() => f.Doc.InsertTable(double.NaN, 2));
            f.ReadOnly(() => f.Doc.InsertTable(1, 1));
            Assert.Equal(1, f.Doc.TableCount);
        },
        ["Cell"] = f =>
        {
            f.Doc.InsertTable(2, 3);
            f.Doc.SetCell(1, 2, 3, "sei");
            Assert.Equal("sei", f.Doc.Cell(1, 2, 3));
            Assert.Contains("1 tables", Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Cell(2, 1, 1)).Message);
            Assert.Contains("2 rows", Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Cell(1, 3, 1)).Message);
            Assert.Contains("3 columns", Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.Cell(1, 1, 4)).Message);
        },
        ["SetCell"] = f =>
        {
            f.Doc.InsertTable(2, 2);
            Assert.True(f.Doc.SetCell(1, 1, 2, "due"));
            Assert.Equal("due", f.Doc.Cell(1, 1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.SetCell(1, 3, 1, "fuori"));
            f.ReadOnly(() => f.Doc.SetCell(1, 1, 1, "bloccato"));
            Assert.Equal(string.Empty, f.Doc.Cell(1, 1, 1));
        },
        ["Bookmarks"] = f =>
        {
            f.Doc.AddBookmark("inizio");
            Assert.Equal(["inizio"], f.Doc.Bookmarks());
        },
        ["AddBookmark"] = f =>
        {
            Assert.True(f.Doc.AddBookmark("inizio"));
            Assert.False(f.Doc.AddBookmark("inizio"));
            Assert.Single(f.Doc.Bookmarks());
            Assert.Throws<ArgumentException>(() => f.Doc.AddBookmark(" "));
            f.ReadOnly(() => f.Doc.AddBookmark("altro"));
        },
        ["GoToBookmark"] = f =>
        {
            f.Doc.AppendParagraph("primo");
            f.Doc.AppendParagraph("secondo");
            f.Doc.Select(2, 3, 3);
            f.Doc.AddBookmark("qui");
            f.Doc.Select(1, 0, 0);
            Assert.True(f.Doc.GoToBookmark("qui"));
            Assert.Equal(f.Scene.Document.Body.Blocks.OfType<ParagraphBlock>().ElementAt(1).Id, f.Scene.Editor.Caret.ParagraphId);
            Assert.Contains("qui", Assert.Throws<ArgumentException>(() => f.Doc.GoToBookmark("altrove")).Message);
            Assert.Throws<ArgumentException>(() => f.Doc.GoToBookmark(string.Empty));
        },
        ["InsertField"] = f =>
        {
            Assert.True(f.Doc.InsertField("paragraphs"));
            Assert.Equal("1", f.First.Text);
            Assert.Contains("date", Assert.Throws<ArgumentException>(() => f.Doc.InsertField("nessuno")).Message);
            Assert.Throws<ArgumentException>(() => f.Doc.InsertField(string.Empty));
            f.ReadOnly(() => f.Doc.InsertField("date"));
        },
        ["UpdateFields"] = f =>
        {
            f.Doc.InsertField("paragraphs");
            f.Doc.AppendParagraph("due");
            f.Doc.AppendParagraph("tre");
            Assert.True(f.Doc.UpdateFields());
            Assert.Equal("3", f.First.Text);
            f.ReadOnly(() => f.Doc.UpdateFields());
        },
        ["SetTrackChanges"] = f =>
        {
            Assert.True(f.Doc.SetTrackChanges(true));
            Assert.True(f.Scene.Document.Changes.IsRecording);
            f.ReadOnly(() => f.Doc.SetTrackChanges(false));
            f.Scene.Document.Changes.ProtectionKey = [1, 2, 3];
            Assert.Contains("password", Assert.Throws<InvalidOperationException>(() => f.Doc.SetTrackChanges(false)).Message);
            Assert.True(f.Scene.Document.Changes.IsRecording);
        },
        ["AcceptAll"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            f.ReadOnly(() => f.Doc.AcceptAll());
            Assert.True(f.Doc.AcceptAll() > 0);
            Assert.Equal(0, f.Doc.ChangeCount);
            Assert.Equal("nuovo", f.Doc.Text);
            Assert.Equal(0, f.Doc.AcceptAll());
        },
        ["RejectAll"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            f.ReadOnly(() => f.Doc.RejectAll());
            Assert.True(f.Doc.RejectAll() > 0);
            Assert.Equal(0, f.Doc.ChangeCount);
            Assert.Equal(string.Empty, f.Doc.Text);
        },
        ["CommentCount"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            f.Doc.AddComment(1, 0, 5, "nota");
            Assert.Equal(1, f.Doc.CommentCount);
        },
        ["NoteCount"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            f.Doc.InsertNote("footnote", "piede");
            Assert.Equal(1, f.Doc.NoteCount);
        },
        ["ObjectCount"] = f =>
        {
            f.AddShape();
            Assert.Equal(1, f.Doc.ObjectCount);
        },
        ["ParagraphInfo"] = f =>
        {
            f.Doc.AppendParagraph("grassetto");
            f.Doc.Bold(1, true);
            using var info = System.Text.Json.JsonDocument.Parse(f.Doc.ParagraphInfo(1));
            Assert.True(info.RootElement.GetProperty("runs")[0].GetProperty("bold").GetBoolean());
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.ParagraphInfo(4));
        },
        ["TableInfo"] = f =>
        {
            f.Doc.InsertTable(2, 3);
            f.Doc.SetCell(1, 2, 3, "ultima");
            using var info = System.Text.Json.JsonDocument.Parse(f.Doc.TableInfo(1));
            Assert.Equal(3, info.RootElement.GetProperty("columns").GetInt32());
            Assert.Equal("ultima", info.RootElement.GetProperty("cells")[1][2].GetProperty("text").GetString());
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.TableInfo(2));
        },
        ["Objects"] = f =>
        {
            f.AddShape();
            using var objects = System.Text.Json.JsonDocument.Parse(f.Doc.Objects());
            var item = Assert.Single(objects.RootElement.EnumerateArray());
            Assert.Equal("shape", item.GetProperty("content").GetProperty("type").GetString());
            Assert.Equal("dentro", item.GetProperty("content").GetProperty("text").GetString());
            Assert.Equal(4, item.GetProperty("widthCm").GetDouble(), 2);
        },
        ["Comments"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            var id = f.Doc.AddComment(1, 1, 3, "nota");
            f.Doc.ReplyComment(id, "risposta");
            using var comments = System.Text.Json.JsonDocument.Parse(f.Doc.Comments());
            var all = comments.RootElement.EnumerateArray().ToList();
            Assert.Equal(2, all.Count);
            Assert.Equal(1, all[0].GetProperty("paragraph").GetInt32());
            Assert.Equal(id, all[1].GetProperty("replyTo").GetString());
        },
        ["Notes"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            f.Doc.InsertNote("endnote", "chiusura");
            using var notes = System.Text.Json.JsonDocument.Parse(f.Doc.Notes());
            Assert.Equal("Endnote", notes.RootElement.GetProperty("notes")[0].GetProperty("kind").GetString());
            Assert.Contains("chiusura", notes.RootElement.GetProperty("notes")[0].GetProperty("text").GetString());
        },
        ["Changes"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            using var changes = System.Text.Json.JsonDocument.Parse(f.Doc.Changes());
            var change = Assert.Single(changes.RootElement.EnumerateArray());
            Assert.Equal("Insertion", change.GetProperty("kind").GetString());
            Assert.Equal("nuovo", change.GetProperty("text").GetString());
        },
        ["Fields"] = f =>
        {
            f.Doc.InsertField("page");
            f.Scene.Document.Styles.Page.All.First().Footer.Default.Add(new PulseOffice.Documents.Blocks.ParagraphBlock("footer-field",
                new PulseOffice.Text.Rich.TextParagraph("nome") { Runs = [new PulseOffice.Text.Rich.TextRun("nome") { Field = PulseOffice.Text.Rich.TextFieldKind.FileName }] }));
            var fields = f.Doc.Fields();
            Assert.Contains("PageNumber", fields);
            Assert.Contains("\"story\":\"footer:", fields);
            Assert.Contains("FileName", fields);
        },
        ["RangeLinks"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            Assert.Equal("[]", f.Doc.RangeLinks());
            f.AddLinkedPicture();
            Assert.Equal("[{\"number\":1,\"source\":\"/books/a.ods\",\"sheet\":\"Q1\",\"range\":\"A1:B2\",\"form\":\"picture\",\"refresh\":\"manual\"}]", f.Doc.RangeLinks());
        },
        ["SetRangeLinkRefresh"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            f.AddLinkedPicture();
            Assert.True(f.Doc.SetRangeLinkRefresh(1, "15"));
            Assert.Contains("\"refresh\":\"15\"", f.Doc.RangeLinks());
            Assert.Throws<ArgumentException>(() => f.Doc.SetRangeLinkRefresh(1, "often"));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.SetRangeLinkRefresh(2, "open"));
            f.ReadOnly(() => f.Doc.SetRangeLinkRefresh(1, "open"));
        },
        ["Hyperlinks"] = f => Assert.Equal("[]", f.Doc.Hyperlinks()),
        ["ContentControls"] = f => Assert.Equal("[]", f.Doc.ContentControls()),
        ["PageStyles"] = f =>
        {
            using var styles = System.Text.Json.JsonDocument.Parse(f.Doc.PageStyles());
            Assert.Contains(styles.RootElement.EnumerateArray(), style => style.GetProperty("initial").GetBoolean());
        },
        ["Sections"] = f => Assert.Equal("[]", f.Doc.Sections()),
        ["StyleInfo"] = f =>
        {
            Assert.Contains("Heading 1", f.Doc.StyleInfo("paragraph", ""));
            using var heading = System.Text.Json.JsonDocument.Parse(f.Doc.StyleInfo("paragraph", "Heading 1"));
            Assert.Equal("Heading 1", heading.RootElement.GetProperty("name").GetString());
            Assert.Throws<ArgumentException>(() => f.Doc.StyleInfo("nessuna", ""));
            Assert.Throws<ArgumentException>(() => f.Doc.StyleInfo("paragraph", "Inesistente"));
        },
        ["DocumentInfo"] = f =>
        {
            using var info = System.Text.Json.JsonDocument.Parse(f.Doc.DocumentInfo());
            Assert.Equal("None", info.RootElement.GetProperty("protection").GetString());
        },
        ["AddComment"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            Assert.NotEmpty(f.Doc.AddComment(1, 0, 4, "nota"));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.AddComment(1, 0, 40, "nota"));
            Assert.Throws<ArgumentException>(() => f.Doc.AddComment(1, 0, 1, " "));
            f.ReadOnly(() => f.Doc.AddComment(1, 0, 1, "x"));
        },
        ["ReplyComment"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            var id = f.Doc.AddComment(1, 0, 4, "nota");
            Assert.True(f.Doc.ReplyComment(id, "ok"));
            Assert.Equal(2, f.Doc.CommentCount);
            Assert.Throws<ArgumentException>(() => f.Doc.ReplyComment("nessuno", "ok"));
        },
        ["EditComment"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            var id = f.Doc.AddComment(1, 0, 4, "nota");
            Assert.True(f.Doc.EditComment(id, "cambiata"));
            Assert.Contains("cambiata", f.Doc.Comments());
            f.ReadOnly(() => f.Doc.EditComment(id, "x"));
        },
        ["ResolveComment"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            var id = f.Doc.AddComment(1, 0, 4, "nota");
            Assert.True(f.Doc.ResolveComment(id, true));
            Assert.True(f.Scene.Document.Comments.Find(id)!.Resolved);
        },
        ["DeleteComment"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            var id = f.Doc.AddComment(1, 0, 4, "nota");
            Assert.True(f.Doc.DeleteComment(id));
            Assert.Equal(0, f.Doc.CommentCount);
            f.Scene.History.Undo();
            Assert.Equal(1, f.Doc.CommentCount);
        },
        ["InsertNote"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            Assert.True(f.Doc.InsertNote("footnote", "piede"));
            Assert.Throws<ArgumentException>(() => f.Doc.InsertNote("margine", "x"));
            f.ReadOnly(() => f.Doc.InsertNote("footnote", "x"));
        },
        ["InsertImage"] = f =>
        {
            var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-folio-facade-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "dot.png");
            File.WriteAllBytes(path, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
            var permissions = (PulseOffice.Scripting.ScriptExecutionPermissions)f.Scene.Services.GetRequiredService<PulseOffice.Scripting.IScriptExecutionPermissions>();
            Assert.Throws<PulseOffice.Scripting.ScriptPermissionException>(() => f.Doc.InsertImage(path));
            using (permissions.Enter(PulseOffice.Scripting.ScriptPermissions.Sandboxed with { FileSystemRead = true }))
            {
                Assert.True(f.Doc.InsertImage(path));
                Assert.Equal(1, f.Doc.ObjectCount);
                Assert.Throws<ArgumentException>(() => f.Doc.InsertImage("dot.png"));
                f.ReadOnly(() => f.Doc.InsertImage(path));
            }
            Directory.Delete(folder, true);
        },
        ["InsertMedia"] = f =>
        {
            var path = TempFile("tone.wav", [1, 2, 3]);
            Assert.Throws<PulseOffice.Scripting.ScriptPermissionException>(() => f.Doc.InsertMedia(path));
            using (Reading(f))
            {
                Assert.True(f.Doc.InsertMedia(path));
                var media = Assert.IsType<PulseOffice.Document.Embedding.PackagedObject>(((PulseOffice.Documents.Objects.EmbeddedContent)f.Scene.Document.Objects.All.Single().Content).Value);
                Assert.Equal("tone.wav", media.FileName);
                Assert.Throws<ArgumentException>(() => f.Doc.InsertMedia(TempFile("note.exe", [1])));
            }
        },
        ["InsertChart"] = f =>
        {
            var path = TempFile("sales.csv", System.Text.Encoding.UTF8.GetBytes("Month,North,South\nJan,1,2\nFeb,3.5,4\n"));
            using (Reading(f))
            {
                Assert.True(f.Doc.InsertChart(path, "Line"));
                var chart = Assert.IsType<PulseOffice.Charts.ChartDefinition>(((PulseOffice.Documents.Objects.EmbeddedContent)f.Scene.Document.Objects.All.Single().Content).Value);
                Assert.Equal(PulseOffice.Charts.ChartType.Line, chart.Type);
                Assert.Equal(["Jan", "Feb"], chart.InlineData!.Categories);
                Assert.Throws<ArgumentException>(() => f.Doc.InsertChart(path, "Torta"));
                Assert.Throws<ArgumentException>(() => f.Doc.InsertChart(TempFile("bad.csv", System.Text.Encoding.UTF8.GetBytes("a,b\nx,y\n")), "Line"));
            }
        },
        ["DeleteNote"] = f =>
        {
            f.Doc.AppendParagraph("testo");
            f.Doc.InsertNote("footnote", "piede");
            Assert.True(f.Doc.DeleteNote(1));
            Assert.Equal(0, f.Doc.NoteCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.DeleteNote(1));
        },
        ["AcceptChange"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            Assert.True(f.Doc.AcceptChange(1));
            Assert.Equal(0, f.Doc.ChangeCount);
            Assert.Equal("nuovo", f.Doc.Text);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.AcceptChange(1));
        },
        ["RejectChange"] = f =>
        {
            f.Doc.SetTrackChanges(true);
            f.Doc.InsertText("nuovo");
            f.ReadOnly(() => f.Doc.RejectChange(1));
            Assert.True(f.Doc.RejectChange(1));
            Assert.Equal(string.Empty, f.Doc.Text);
        },
        ["DeleteObject"] = f =>
        {
            f.AddShape();
            Assert.True(f.Doc.DeleteObject(1));
            Assert.Equal(0, f.Doc.ObjectCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.DeleteObject(1));
        },
        ["PlaceObject"] = f =>
        {
            f.AddShape();
            Assert.True(f.Doc.PlaceObject(1, 1, 2, 6, 3));
            var item = f.Scene.Document.Objects.All[0];
            Assert.Equal(PulseOffice.Foundation.Units.Twip.FromCentimeters(6), item.Size.Width);
            Assert.Equal(PulseOffice.Foundation.Units.Twip.FromCentimeters(2), item.Placement.Y);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Doc.PlaceObject(1, 0, 0, -1, 3));
        },
        ["SetObjectWrap"] = f =>
        {
            f.AddShape();
            Assert.True(f.Doc.SetObjectWrap(1, "TopAndBottom"));
            Assert.Equal(PulseOffice.Documents.Objects.WrapMode.TopAndBottom, f.Scene.Document.Objects.All[0].Wrap);
            Assert.Throws<ArgumentException>(() => f.Doc.SetObjectWrap(1, "Diagonal"));
        },
    };

    [Fact]
    public void Ogni_membro_del_catalogo_di_Folio_ha_il_suo_caso()
    {
        var members = new FolioScriptApi().Roots.Single().Members.Select(member => member.Member).ToList();

        Assert.Empty(members.Except(Cases.Keys));
        Assert.Empty(Cases.Keys.Except(members));
    }

    [Fact]
    public Task Ogni_membro_di_Folio_da_errore_chiaro_sugli_argomenti_sbagliati_ed_effetto_sui_giusti() => FolioScene.RunAsync(() =>
    {
        var failures = new List<string>();
        foreach (var member in new FolioScriptApi().Roots.Single().Members)
        {
            var scene = new FolioScene();
            try
            {
                Cases[member.Member](new Fixture(scene, scene.Services.GetRequiredService<FolioFacade>()));
            }
            catch (Exception failure)
            {
                failures.Add($"{member.Member}: {failure.Message}");
            }
            finally
            {
                scene.Window.Close();
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
        return Task.CompletedTask;
    });

    private static IDisposable Reading(Fixture f) =>
        ((PulseOffice.Scripting.ScriptExecutionPermissions)f.Scene.Services.GetRequiredService<PulseOffice.Scripting.IScriptExecutionPermissions>())
            .Enter(PulseOffice.Scripting.ScriptPermissions.Sandboxed with { FileSystemRead = true });

    private static string TempFile(string name, byte[] content)
    {
        var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-folio-facade-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
