using PulseOffice.Foundation.Zoom;
using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckFacadeContractTests
{
    private sealed class DirectDispatcher : IScriptDispatcher
    {
        public T Read<T>(Func<T> read) => read();

        public void Change(Action change) => change();

        public void Show(Action show) => show();

        public T Write<T>(Func<T> write) => write();
    }

    internal sealed class Fixture
    {
        private int _current;

        public Fixture()
        {
            Deck.Master = new MasterFactory().CreateStandard(Deck.Theme);
            Actions = new DeckActions(Deck, History, new SlideFactory(), new FakeTextCatalog(), () => IsReadOnly);
            Actions.AddSlide(SlideLayout.TitleSlide, -1);
            Actions.AddSlide(SlideLayout.TitleAndContent, 0);
            var context = new ActiveDeckContext();
            context.Attach(new DeckTarget(Deck, Actions, () => null, () => _current, () => { },
                _ => { }, () => false, () => null, () => [], chosen => Selection = chosen, index => _current = index, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
                () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
                new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));
            Facade = new DeckFacadeFactory().Create(new DirectDispatcher(), context, Permissions);
        }

        public PulseOffice.Scripting.ScriptExecutionPermissions Permissions { get; } = new();

        public Presentation Deck { get; } = new();

        public UndoStack History { get; } = new();

        public DeckActions Actions { get; }

        public DeckFacade Facade { get; }

        public bool IsReadOnly { get; set; }

        public IReadOnlyList<SlideElement> Selection { get; private set; } = [];

        public int Current => _current;

        public void ReadOnly(Action write)
        {
            IsReadOnly = true;
            Assert.Equal("The presentation is read-only.", Assert.Throws<InvalidOperationException>(write).Message);
            IsReadOnly = false;
        }

        public string AddTable()
        {
            var table = new PulseOffice.Document.Embedding.DataTableObject
            {
                Id = "tabella",
                Query = new PulseOffice.Document.Embedding.DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new PulseOffice.Document.Embedding.DataSnapshot
                {
                    Columns = [new("A", PulseOffice.Document.Embedding.DataValueKind.Text), new("B", PulseOffice.Document.Embedding.DataValueKind.Text)],
                    Rows = [["a1", "b1"], ["a2", "b2"]],
                },
            };
            Actions.InsertObject(Deck.Slides[1], new ObjectElement { Id = "oggetto", Content = table, ZOrder = 99 });
            return "oggetto";
        }

        public void AddLinkedTable()
        {
            var placed = (ObjectElement)Deck.Slides[1].Find(AddTable())!;
            Actions.ReplaceElement(Deck.Slides[1], placed with { Content = placed.Content with { RangeLink = new PulseOffice.Document.Embedding.SheetRangeLink("/books/a.ods", "Q1", "A1:B2") } }, "deck.action.links");
        }

        public T Reading<T>(Func<T> read)
        {
            using (Permissions.Enter(PulseOffice.Scripting.ScriptPermissions.Sandboxed with { FileSystemRead = true }))
                return read();
        }

        public string File(string name, byte[] content)
        {
            var folder = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-deck-facade-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, name);
            System.IO.File.WriteAllBytes(path, content);
            return path;
        }

        public PulseOffice.Document.Embedding.DataTableObject Table() =>
            (PulseOffice.Document.Embedding.DataTableObject)((ObjectElement)Deck.Slides[1].Find("oggetto")!).Content;

        public SlideMaster CustomLayoutMaster(out string layoutId)
        {
            layoutId = Facade.DuplicateLayout(string.Empty, "TitleOnly", "Copia");
            return Deck.Masters[0];
        }

        public void Missing(Action use)
        {
            Assert.Contains($"has {Deck.Slides.Count} slides", Assert.Throws<ArgumentOutOfRangeException>(use).Message);
        }
    }

    private readonly IReadOnlyDictionary<string, Action<Fixture>> Cases = new Dictionary<string, Action<Fixture>>
    {
        ["Name"] = f => Assert.Equal(string.Empty, f.Facade.Name),
        ["SlideCount"] = f => Assert.Equal(2, f.Facade.SlideCount),
        ["CurrentSlide"] = f =>
        {
            f.Facade.GoTo(2);
            Assert.Equal(2, f.Facade.CurrentSlide);
        },
        ["MacroCount"] = f => Assert.Equal(f.Deck.Macros.All.Count, f.Facade.MacroCount),
        ["GoTo"] = f =>
        {
            Assert.True(f.Facade.GoTo(2));
            Assert.Equal(2, f.Facade.CurrentSlide);
            f.Missing(() => f.Facade.GoTo(3));
            Assert.Throws<ArgumentException>(() => f.Facade.GoTo(double.NaN));
        },
        ["AddSlide"] = f =>
        {
            Assert.Equal(3, f.Facade.AddSlide());
            Assert.Equal(3, f.Deck.Slides.Count);
            f.ReadOnly(() => f.Facade.AddSlide());
            Assert.Equal(3, f.Deck.Slides.Count);
        },
        ["DeleteSlide"] = f =>
        {
            f.Missing(() => f.Facade.DeleteSlide(0));
            f.ReadOnly(() => f.Facade.DeleteSlide(1));
            Assert.True(f.Facade.DeleteSlide(1));
            Assert.Single(f.Deck.Slides);
            Assert.Contains("at least one slide", Assert.Throws<InvalidOperationException>(() => f.Facade.DeleteSlide(1)).Message);
            Assert.Single(f.Deck.Slides);
        },
        ["Title"] = f =>
        {
            f.Facade.SetTitle(2, "Agenda");
            Assert.Equal("Agenda", f.Facade.Title(2));
            f.Missing(() => f.Facade.Title(3));
        },
        ["SetTitle"] = f =>
        {
            Assert.True(f.Facade.SetTitle(1, "Benvenuti"));
            Assert.Equal("Benvenuti", f.Deck.Slides[0].Placeholder(PlaceholderRole.Title)!.Text.PlainText);
            f.Missing(() => f.Facade.SetTitle(9, "fuori"));
            f.ReadOnly(() => f.Facade.SetTitle(1, "bloccato"));
            var blank = f.Actions.AddSlide(SlideLayout.Blank, 1)!;
            Assert.False(f.Facade.SetTitle(f.Deck.IndexOf(blank) + 1, "senza segnaposto"));
        },
        ["Body"] = f =>
        {
            f.Facade.SetBody(2, "uno\ndue");
            Assert.Equal("uno\ndue", f.Facade.Body(2));
            f.Missing(() => f.Facade.Body(0));
        },
        ["SetBody"] = f =>
        {
            Assert.True(f.Facade.SetBody(1, "Sottotitolo"));
            Assert.Equal("Sottotitolo", f.Deck.Slides[0].Placeholder(PlaceholderRole.Subtitle)!.Text.PlainText);
            f.Missing(() => f.Facade.SetBody(3, "fuori"));
            f.ReadOnly(() => f.Facade.SetBody(2, "bloccato"));
        },
        ["Notes"] = f =>
        {
            f.Facade.SetNotes(1, "ricordare");
            Assert.Equal("ricordare", f.Facade.Notes(1));
            f.Missing(() => f.Facade.Notes(3));
        },
        ["SetNotes"] = f =>
        {
            Assert.True(f.Facade.SetNotes(2, "appunti"));
            Assert.Equal("appunti", f.Deck.Slides[1].Notes);
            f.Missing(() => f.Facade.SetNotes(3, "fuori"));
            f.ReadOnly(() => f.Facade.SetNotes(2, "bloccato"));
            Assert.Equal("appunti", f.Deck.Slides[1].Notes);
        },
        ["Hide"] = f =>
        {
            Assert.True(f.Facade.Hide(2, true));
            Assert.True(f.Deck.Slides[1].Hidden);
            f.Missing(() => f.Facade.Hide(3, true));
            f.ReadOnly(() => f.Facade.Hide(2, false));
            Assert.True(f.Deck.Slides[1].Hidden);
        },
        ["SlideInfo"] = f =>
        {
            using var info = System.Text.Json.JsonDocument.Parse(f.Facade.SlideInfo(2));
            Assert.Equal("TitleAndContent", info.RootElement.GetProperty("layout").GetString());
            Assert.Equal(2, info.RootElement.GetProperty("shapeCount").GetInt32());
            f.Missing(() => f.Facade.SlideInfo(3));
        },
        ["Shapes"] = f =>
        {
            f.Facade.SetTitle(2, "Titolo");
            f.AddTable();
            using var shapes = System.Text.Json.JsonDocument.Parse(f.Facade.Shapes(2));
            var all = shapes.RootElement.EnumerateArray().ToList();
            Assert.Contains(all, shape => shape.GetProperty("type").GetString() == "text" && shape.GetProperty("text").GetString() == "Titolo");
            var table = Assert.Single(all, shape => shape.GetProperty("type").GetString() == "table");
            Assert.Equal("B", table.GetProperty("content").GetProperty("cells")[0][1].GetString());
            Assert.Equal("b2", table.GetProperty("content").GetProperty("cells")[2][1].GetString());
        },
        ["Transition"] = f =>
        {
            f.Facade.SetTransition(1, "Push", "Left", 800);
            using var transition = System.Text.Json.JsonDocument.Parse(f.Facade.Transition(1));
            Assert.Equal("Push", transition.RootElement.GetProperty("kind").GetString());
            Assert.Equal(800, transition.RootElement.GetProperty("durationMs").GetInt32());
        },
        ["Background"] = f =>
        {
            using var none = System.Text.Json.JsonDocument.Parse(f.Facade.Background(1));
            Assert.Equal(System.Text.Json.JsonValueKind.Null, none.RootElement.GetProperty("color").ValueKind);
            f.Facade.SetBackgroundColor(1, "#112233");
            using var solid = System.Text.Json.JsonDocument.Parse(f.Facade.Background(1));
            Assert.Equal("#112233", solid.RootElement.GetProperty("color").GetString());
            Assert.Equal("Solid", solid.RootElement.GetProperty("fill").GetString());
            f.Missing(() => f.Facade.Background(3));
        },
        ["SetBackgroundColor"] = f =>
        {
            Assert.True(f.Facade.SetBackgroundColor(2, "#a0b0c0"));
            Assert.Equal("#A0B0C0", f.Deck.Slides[1].BackgroundFill!.ColorHex);
            f.Actions.History.Undo();
            Assert.Null(f.Deck.Slides[1].BackgroundFill);
            Assert.Throws<ArgumentException>(() => f.Facade.SetBackgroundColor(2, "red"));
            f.ReadOnly(() => f.Facade.SetBackgroundColor(2, "#000000"));
            Assert.Null(f.Deck.Slides[1].BackgroundFill);
            f.Facade.SetBackgroundColor(2, "#000000");
            Assert.True(f.Facade.SetBackgroundColor(2, ""));
            Assert.Null(f.Deck.Slides[1].BackgroundFill);
            f.Missing(() => f.Facade.SetBackgroundColor(5, "#000000"));
        },
        ["Animations"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fly-in", "AfterPrevious", 100, 400);
            using var animations = System.Text.Json.JsonDocument.Parse(f.Facade.Animations(2));
            var effect = Assert.Single(animations.RootElement.EnumerateArray());
            Assert.Equal("fly-in", effect.GetProperty("preset").GetString());
            Assert.Equal(1, effect.GetProperty("shape").GetInt32());
            Assert.Equal("AfterPrevious", effect.GetProperty("trigger").GetString());
        },
        ["Comments"] = f =>
        {
            f.Facade.AddComment(1, "rivedere");
            using var comments = System.Text.Json.JsonDocument.Parse(f.Facade.Comments(1));
            var comment = Assert.Single(comments.RootElement.EnumerateArray());
            Assert.Equal("Revisore", comment.GetProperty("author").GetString());
        },
        ["Groups"] = f =>
        {
            f.Facade.SetTitle(2, "Titolo");
            f.AddTable();
            var ids = f.Deck.Slides[1].Elements.Select(element => element.Id).ToList();
            f.Deck.Slides[1].AddGroup(new SlideGroup("inner", [ids[0]]));
            f.Deck.Slides[1].AddGroup(new SlideGroup("outer", ["inner", ids[1]]) { Name = "Pair" });
            using var groups = System.Text.Json.JsonDocument.Parse(f.Facade.Groups(2));
            var outer = Assert.Single(groups.RootElement.EnumerateArray(), group => group.GetProperty("id").GetString() == "outer");
            Assert.Equal("Pair", outer.GetProperty("name").GetString());
            Assert.Equal(2, outer.GetProperty("children").GetInt32());
            Assert.Equal(1, outer.GetProperty("groups").GetInt32());
            Assert.Equal(System.Text.Json.JsonValueKind.Null, outer.GetProperty("parent").ValueKind);
            f.Missing(() => f.Facade.Groups(3));
        },
        ["Masters"] = f =>
        {
            using var masters = System.Text.Json.JsonDocument.Parse(f.Facade.Masters());
            Assert.NotEmpty(masters.RootElement[0].GetProperty("layouts").EnumerateArray());
        },
        ["Sections"] = f =>
        {
            f.Facade.SetSection(2, "Fine");
            Assert.Contains("Fine", f.Facade.Sections());
        },
        ["Sounds"] = f =>
        {
            f.Deck.Sounds.Add(new EmbeddedSound("Media/beep.wav", "audio/wav", [1, 2]));
            Assert.Contains("Media/beep.wav", f.Facade.Sounds(), StringComparison.Ordinal);
        },
        ["SetAnimationTiming"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            Assert.True(f.Facade.SetAnimationTiming(2, 1, 100, 700, 3, "Count", true));
            var effect = f.Deck.Slides[1].Animations[0];
            Assert.Equal((100, 700, 3, true), (effect.DelayMs, effect.DurationMs, effect.Repeat, effect.Rewind));
            Assert.Throws<ArgumentException>(() => f.Facade.SetAnimationTiming(2, 1, 0, 500, 1, "Sometimes", false));
            f.ReadOnly(() => f.Facade.SetAnimationTiming(2, 1, 0, 500, 1, "Count", false));
        },
        ["SetAnimationOptions"] = f =>
        {
            f.Deck.Sounds.Add(new EmbeddedSound("Media/beep.wav", "audio/wav", [1, 2]));
            f.Facade.AddAnimation(2, 1, "Entrance", "fly-in", "OnClick", 0, 500);
            Assert.True(f.Facade.SetAnimationOptions(2, 1, "from-left", "Word", "Media/beep.wav"));
            var effect = f.Deck.Slides[1].Animations[0];
            Assert.Equal(("from-left", TextIterationUnit.Word, "Media/beep.wav"), (effect.Subtype, effect.TextBy, effect.SoundPath));
            Assert.Throws<ArgumentException>(() => f.Facade.SetAnimationOptions(2, 1, "", "", "/elsewhere/beep.wav"));
            f.ReadOnly(() => f.Facade.SetAnimationOptions(2, 1, "", "", ""));
        },
        ["SetMotionPath"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "MotionPath", "line", "OnClick", 0, 500);
            Assert.True(f.Facade.SetMotionPath(2, 1, "M 0 0 L 0.2 0.1 E"));
            Assert.Equal("M 0 0 L 0.2 0.1 E", f.Deck.Slides[1].Animations[0].MotionPath);
            Assert.Throws<ArgumentException>(() => f.Facade.SetMotionPath(2, 1, "L 1 1"));
            f.ReadOnly(() => f.Facade.SetMotionPath(2, 1, "M 0 0 L 0.1 0 E"));
        },
        ["MoveAnimation"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            f.Facade.AddAnimation(2, 1, "Exit", "fade", "OnClick", 0, 500);
            Assert.True(f.Facade.MoveAnimation(2, 2, 1));
            Assert.Equal(AnimationCategory.Exit, f.Deck.Slides[1].Animations[0].Category);
            f.ReadOnly(() => f.Facade.MoveAnimation(2, 1, 2));
        },
        ["SetTransitionSound"] = f =>
        {
            f.Deck.Sounds.Add(new EmbeddedSound("Media/beep.wav", "audio/wav", [1, 2]));
            Assert.True(f.Facade.SetTransitionSound(2, "Media/beep.wav", true, false));
            Assert.Equal(("Media/beep.wav", true), (f.Deck.Slides[1].Transition.SoundPath, f.Deck.Slides[1].Transition.LoopSoundUntilNext));
            Assert.True(f.Facade.SetTransitionSound(2, "", false, true));
            Assert.True(f.Deck.Slides[1].Transition.StopPreviousSound);
            f.ReadOnly(() => f.Facade.SetTransitionSound(2, "", false, false));
        },
        ["ShowSettings"] = f =>
        {
            using var settings = System.Text.Json.JsonDocument.Parse(f.Facade.ShowSettings());
            Assert.Equal(1, settings.RootElement.GetProperty("firstSlideNumber").GetInt32());
        },
        ["MoveSlide"] = f =>
        {
            var first = f.Deck.Slides[0];
            Assert.True(f.Facade.MoveSlide(1, 2));
            Assert.Same(first, f.Deck.Slides[1]);
            f.Missing(() => f.Facade.MoveSlide(1, 3));
            f.ReadOnly(() => f.Facade.MoveSlide(1, 2));
        },
        ["DuplicateSlide"] = f =>
        {
            Assert.Equal(2, f.Facade.DuplicateSlide(1));
            Assert.Equal(3, f.Deck.Slides.Count);
            f.ReadOnly(() => f.Facade.DuplicateSlide(1));
        },
        ["SetLayout"] = f =>
        {
            Assert.True(f.Facade.SetLayout(2, "TitleOnly"));
            Assert.Equal(SlideLayout.TitleOnly, f.Deck.Slides[1].Layout);
            Assert.Throws<ArgumentException>(() => f.Facade.SetLayout(2, "Nessuno"));
            f.ReadOnly(() => f.Facade.SetLayout(2, "Blank"));
        },
        ["RenameSlide"] = f =>
        {
            Assert.True(f.Facade.RenameSlide(1, "Copertina"));
            Assert.Equal("Copertina", f.Deck.Slides[0].Name);
            f.ReadOnly(() => f.Facade.RenameSlide(1, "x"));
        },
        ["SetSection"] = f =>
        {
            Assert.True(f.Facade.SetSection(1, "Inizio"));
            Assert.Equal("Inizio", f.Deck.Slides[0].SectionName);
            f.ReadOnly(() => f.Facade.SetSection(1, "x"));
        },
        ["SetShapeText"] = f =>
        {
            Assert.True(f.Facade.SetShapeText(2, 2, "corpo nuovo"));
            Assert.Contains("corpo nuovo", f.Facade.Shapes(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetShapeText(2, 9, "x"));
            f.ReadOnly(() => f.Facade.SetShapeText(2, 1, "x"));
        },
        ["SelectShape"] = f =>
        {
            Assert.True(f.Facade.SelectShape(2, 1));
            Assert.Equal(1, f.Current);
            Assert.Contains(Assert.Single(f.Selection), f.Deck.Slides[1].Elements);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SelectShape(2, 9));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SelectShape(9, 1));
        },
        ["PlaceShape"] = f =>
        {
            Assert.True(f.Facade.PlaceShape(2, 1, 1, 2, 10, 3));
            var placed = f.Deck.Slides[1].Elements.Single(element => element.Bounds.Width == PulseOffice.Foundation.Units.Twip.FromCentimeters(10));
            Assert.Equal(PulseOffice.Foundation.Units.Twip.FromCentimeters(2), placed.Bounds.Top);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.PlaceShape(2, 1, 0, 0, 0, 1));
        },
        ["DeleteShape"] = f =>
        {
            Assert.True(f.Facade.DeleteShape(2, 1));
            Assert.Single(f.Deck.Slides[1].Elements);
            f.ReadOnly(() => f.Facade.DeleteShape(2, 1));
        },
        ["SetTableCell"] = f =>
        {
            f.AddTable();
            Assert.True(f.Facade.SetTableCell(2, 3, 1, 2, "nuovo"));
            Assert.Contains("nuovo", f.Facade.Shapes(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetTableCell(2, 3, 5, 1, "x"));
            Assert.Throws<ArgumentException>(() => f.Facade.SetTableCell(2, 1, 1, 1, "x"));
        },
        ["SetTransition"] = f =>
        {
            Assert.True(f.Facade.SetTransition(2, "Fade", "", 300));
            Assert.Equal(TransitionKind.Fade, f.Deck.Slides[1].Transition.Kind);
            Assert.Throws<ArgumentException>(() => f.Facade.SetTransition(2, "Spin", "", 300));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetTransition(2, "Fade", "", -1));
            f.ReadOnly(() => f.Facade.SetTransition(2, "Cut", "", 0));
        },
        ["SetAdvance"] = f =>
        {
            Assert.True(f.Facade.SetAdvance(2, "AfterTime", 2000));
            Assert.Equal(2000, f.Deck.Slides[1].Transition.AdvanceAfterMs);
            f.ReadOnly(() => f.Facade.SetAdvance(2, "OnClick", 0));
        },
        ["AddAnimation"] = f =>
        {
            Assert.Equal(1, f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500));
            Assert.Throws<ArgumentException>(() => f.Facade.AddAnimation(2, 1, "Entrance", "", "OnClick", 0, 500));
            f.ReadOnly(() => f.Facade.AddAnimation(2, 1, "Exit", "fade", "OnClick", 0, 500));
        },
        ["GroupAnimationText"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            Assert.True(f.Facade.GroupAnimationText(2, 1, 1));
            Assert.True(f.Facade.GroupAnimationText(2, 1, 0));
            Assert.Single(f.Deck.Slides[1].Animations);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.GroupAnimationText(2, 1, 1.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.GroupAnimationText(2, 1, -1));
            f.ReadOnly(() => f.Facade.GroupAnimationText(2, 1, 1));
        },
        ["SetAnimationTrigger"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            Assert.True(f.Facade.SetAnimationTrigger(2, 1, 2));
            Assert.Equal(f.Deck.Slides[1].InZOrder().ElementAt(1).Id, f.Deck.Slides[1].Animations[0].TriggerShapeId);
            f.Facade.SetAnimationTrigger(2, 1, 0);
            Assert.False(f.Deck.Slides[1].Animations[0].IsTriggered);
            f.ReadOnly(() => f.Facade.SetAnimationTrigger(2, 1, 1));
        },
        ["SetMediaStart"] = f =>
        {
            var shape = Film(f);
            Assert.True(f.Facade.SetMediaStart(2, shape, "AfterPrevious", 250));
            var play = Assert.Single(f.Deck.Slides[1].Animations);
            Assert.Equal((MediaPresets.Play, AnimationTrigger.AfterPrevious, 250), (play.Preset, play.Trigger, play.DelayMs));
            Assert.Contains("\"start\":\"AfterPrevious\"", f.Facade.Shapes(2));
            Assert.Throws<ArgumentException>(() => f.Facade.SetMediaStart(2, 1, "AfterPrevious", 0));
            f.ReadOnly(() => f.Facade.SetMediaStart(2, shape, "WhenClicked", 0));
        },
        ["SetMediaPlayback"] = f =>
        {
            var shape = Film(f);
            Assert.True(f.Facade.SetMediaPlayback(2, shape, true, 999, true, true, true));
            var film = f.Deck.Slides[1].Elements.OfType<MediaElement>().Single();
            Assert.Equal((true, 999, true, true, true), (film.Loop, film.StopAfterSlides, film.HideWhenStopped, film.RewindWhenFinished, film.FullScreen));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetMediaPlayback(2, shape, false, 0, false, false, false));
            f.ReadOnly(() => f.Facade.SetMediaPlayback(2, shape, false, 1, false, false, false));
        },
        ["RemoveAnimation"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            Assert.True(f.Facade.RemoveAnimation(2, 1));
            Assert.Empty(f.Deck.Slides[1].Animations);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.RemoveAnimation(2, 1));
        },
        ["ClearAnimations"] = f =>
        {
            f.Facade.AddAnimation(2, 1, "Entrance", "fade", "OnClick", 0, 500);
            f.Facade.AddAnimation(2, 2, "Entrance", "fade", "OnClick", 0, 500);
            Assert.Equal(2, f.Facade.ClearAnimations(2));
            Assert.Empty(f.Deck.Slides[1].Animations);
            f.Actions.History.Undo();
            Assert.Equal(2, f.Deck.Slides[1].Animations.Count);
        },
        ["RangeLinks"] = f =>
        {
            Assert.Equal("[]", f.Facade.RangeLinks());
            f.AddLinkedTable();
            Assert.Contains("\"range\":\"A1:B2\",\"form\":\"table\",\"refresh\":\"manual\"", f.Facade.RangeLinks());
        },
        ["SetRangeLinkRefresh"] = f =>
        {
            f.AddLinkedTable();
            Assert.True(f.Facade.SetRangeLinkRefresh(1, "open"));
            Assert.Contains("\"refresh\":\"open\"", f.Facade.RangeLinks());
            Assert.Throws<ArgumentException>(() => f.Facade.SetRangeLinkRefresh(1, "often"));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetRangeLinkRefresh(3, "open"));
        },
        ["AddComment"] = f =>
        {
            Assert.True(f.Facade.AddComment(2, "nota"));
            Assert.Single(f.Deck.Slides[1].Comments);
            Assert.Throws<ArgumentException>(() => f.Facade.AddComment(2, " "));
            f.ReadOnly(() => f.Facade.AddComment(2, "x"));
        },
        ["DeleteComment"] = f =>
        {
            f.Facade.AddComment(2, "nota");
            Assert.True(f.Facade.DeleteComment(2, 1));
            Assert.Empty(f.Deck.Slides[1].Comments);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.DeleteComment(2, 1));
        },
        ["RenameMaster"] = f =>
        {
            Assert.True(f.Facade.RenameMaster(f.Deck.Masters[0].Id, "Aziendale"));
            Assert.Equal("Aziendale", f.Deck.Masters[0].Name);
            Assert.Throws<ArgumentException>(() => f.Facade.RenameMaster("nessuno", "x"));
            Assert.Throws<ArgumentException>(() => f.Facade.RenameMaster(string.Empty, " "));
            f.ReadOnly(() => f.Facade.RenameMaster(string.Empty, "bloccato"));
        },
        ["RenameLayout"] = f =>
        {
            f.CustomLayoutMaster(out var id);
            Assert.True(f.Facade.RenameLayout(string.Empty, id, "Riepilogo"));
            Assert.Equal("Riepilogo", f.Deck.Masters[0].Layouts.Single(layout => layout.Id == id).Name);
            Assert.Contains("standard", Assert.Throws<InvalidOperationException>(() => f.Facade.RenameLayout(string.Empty, "TitleOnly", "x")).Message);
            Assert.Throws<ArgumentException>(() => f.Facade.RenameLayout(string.Empty, "nessuno", "x"));
        },
        ["DuplicateLayout"] = f =>
        {
            var before = f.Deck.Masters[0].Layouts.Count;
            var id = f.Facade.DuplicateLayout(string.Empty, "TitleOnly", "Copia");
            Assert.Equal(before + 1, f.Deck.Masters[0].Layouts.Count);
            Assert.Equal("Copia", f.Deck.Masters[0].Layouts.Single(layout => layout.Id == id).Name);
            f.ReadOnly(() => f.Facade.DuplicateLayout(string.Empty, "TitleOnly", "x"));
        },
        ["DeleteLayout"] = f =>
        {
            f.CustomLayoutMaster(out var id);
            f.Facade.ApplyLayout(2, string.Empty, id);
            Assert.Contains("used by 1", Assert.Throws<InvalidOperationException>(() => f.Facade.DeleteLayout(string.Empty, id)).Message);
            f.Facade.ApplyLayout(2, string.Empty, "TitleAndContent");
            Assert.True(f.Facade.DeleteLayout(string.Empty, id));
            Assert.DoesNotContain(f.Deck.Masters[0].Layouts, layout => layout.Id == id);
            Assert.Throws<InvalidOperationException>(() => f.Facade.DeleteLayout(string.Empty, "Blank"));
        },
        ["DeleteUnusedLayouts"] = f =>
        {
            var before = f.Deck.Masters[0].Layouts.Count;
            f.Facade.DuplicateLayout(string.Empty, "TitleOnly", "Uno");
            f.Facade.DuplicateLayout(string.Empty, "Blank", "Due");
            f.History.Clear();
            Assert.Equal(2, f.Facade.DeleteUnusedLayouts());
            Assert.Equal(before, f.Deck.Masters[0].Layouts.Count);
            f.History.Undo();
            Assert.Equal(before + 2, f.Deck.Masters[0].Layouts.Count);
            Assert.False(f.History.CanUndo);
            f.ReadOnly(() => f.Facade.DeleteUnusedLayouts());
        },
        ["DeleteMaster"] = f =>
        {
            f.Actions.AddMaster(f.Deck.Masters[0] with { Id = f.Deck.NextMasterId(), Name = "Secondo" });
            Assert.Contains("first master", Assert.Throws<InvalidOperationException>(() => f.Facade.DeleteMaster(f.Deck.Masters[0].Name)).Message);
            f.Facade.ApplyLayout(2, "Secondo", "TitleAndContent");
            Assert.Contains("used by 1", Assert.Throws<InvalidOperationException>(() => f.Facade.DeleteMaster("Secondo")).Message);
            f.Facade.ApplyLayout(2, string.Empty, "TitleAndContent");
            Assert.True(f.Facade.DeleteMaster("Secondo"));
            Assert.Single(f.Deck.Masters);
        },
        ["DeleteUnusedMasters"] = f =>
        {
            f.Actions.AddMaster(f.Deck.Masters[0] with { Id = f.Deck.NextMasterId(), Name = "Secondo" });
            f.Actions.AddMaster(f.Deck.Masters[0] with { Id = f.Deck.NextMasterId(), Name = "Terzo" });
            f.History.Clear();
            Assert.Equal(2, f.Facade.DeleteUnusedMasters());
            Assert.Single(f.Deck.Masters);
            f.History.Undo();
            Assert.Equal(3, f.Deck.Masters.Count);
            Assert.Equal(0, new Fixture().Facade.DeleteUnusedMasters());
        },
        ["ApplyLayout"] = f =>
        {
            Assert.True(f.Facade.ApplyLayout(2, string.Empty, "TitleOnly"));
            Assert.Equal(SlideLayout.TitleOnly, f.Deck.Slides[1].Layout);
            f.Missing(() => f.Facade.ApplyLayout(5, string.Empty, "TitleOnly"));
            Assert.Throws<ArgumentException>(() => f.Facade.ApplyLayout(2, string.Empty, "nessuno"));
            f.ReadOnly(() => f.Facade.ApplyLayout(2, string.Empty, "Blank"));
        },
        ["SetPlaceholderText"] = f =>
        {
            Assert.True(f.Facade.SetPlaceholderText(string.Empty, "TitleOnly", "Title", "Scrivi il titolo"));
            Assert.Equal("Scrivi il titolo", f.Deck.Masters[0].Template(SlideLayout.TitleOnly).Placeholders.Single(p => p.Role == PlaceholderRole.Title).Seed.Text);
            Assert.Throws<ArgumentException>(() => f.Facade.SetPlaceholderText(string.Empty, "Blank", "Title", "x"));
            Assert.Throws<ArgumentException>(() => f.Facade.SetPlaceholderText(string.Empty, "TitleOnly", "Nessuno", "x"));
            f.ReadOnly(() => f.Facade.SetPlaceholderText(string.Empty, "TitleOnly", "Title", "x"));
        },
        ["SetPlaceholderFormat"] = f =>
        {
            Assert.True(f.Facade.SetPlaceholderFormat(string.Empty, "TitleOnly", "Title", true, true, 40, "#DC2626", "Center"));
            var seed = f.Deck.Masters[0].Template(SlideLayout.TitleOnly).Placeholders.Single(p => p.Role == PlaceholderRole.Title).Seed;
            Assert.True(seed.Bold && seed.Italic);
            Assert.Equal(40, seed.FontSize);
            Assert.Equal(0xFFDC2626u, seed.Color);
            Assert.Equal(TextAlign.Center, seed.Align);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetPlaceholderFormat(string.Empty, "TitleOnly", "Title", true, true, 0, string.Empty, string.Empty));
            Assert.Throws<ArgumentException>(() => f.Facade.SetPlaceholderFormat(string.Empty, "TitleOnly", "Title", true, true, 20, "rosso", string.Empty));
        },
        ["SetMasterBackground"] = f =>
        {
            Assert.True(f.Facade.SetMasterBackground(string.Empty, "#102030"));
            Assert.Equal("#102030", f.Deck.Masters[0].BackgroundFill!.ColorHex);
            Assert.True(f.Facade.SetMasterBackground(string.Empty, string.Empty));
            Assert.Null(f.Deck.Masters[0].BackgroundFill);
            Assert.Throws<ArgumentException>(() => f.Facade.SetMasterBackground(string.Empty, "blu"));
            f.ReadOnly(() => f.Facade.SetMasterBackground(string.Empty, "#000000"));
        },
        ["SetLayoutBackground"] = f =>
        {
            Assert.True(f.Facade.SetLayoutBackground(string.Empty, "Blank", "Accent1"));
            Assert.Equal(ColorRole.Accent1, f.Deck.Masters[0].Template(SlideLayout.Blank).Background);
            Assert.True(f.Facade.SetLayoutBackground(string.Empty, "Blank", string.Empty));
            Assert.Null(f.Deck.Masters[0].Template(SlideLayout.Blank).Background);
            Assert.Throws<ArgumentException>(() => f.Facade.SetLayoutBackground(string.Empty, "Blank", "Viola"));
        },
        ["InsertTableRows"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.InsertTableRows(2, shape, 2, 2));
            Assert.Equal(4, f.Table().Snapshot.Rows.Count);
            Assert.Equal("a1", f.Table().Snapshot.Rows[2][0]);
            Assert.True(f.Facade.InsertTableRows(2, shape, 6, 1));
            Assert.Equal(5, f.Table().Snapshot.Rows.Count);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.InsertTableRows(2, shape, 1, 0));
            Assert.Throws<ArgumentException>(() => f.Facade.InsertTableRows(2, 1, 1, 1));
            f.ReadOnly(() => f.Facade.InsertTableRows(2, shape, 2, 1));
        },
        ["DeleteTableRows"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.DeleteTableRows(2, shape, 2, 1));
            Assert.Equal("a2", Assert.Single(f.Table().Snapshot.Rows)[0]);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.DeleteTableRows(2, shape, 2, 1));
        },
        ["InsertTableColumns"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.InsertTableColumns(2, shape, 1, 1));
            Assert.Equal(3, f.Table().Snapshot.Columns.Count);
            Assert.Equal("a1", f.Table().Snapshot.Rows[0][1]);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.InsertTableColumns(2, shape, 9, 1));
        },
        ["DeleteTableColumns"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.DeleteTableColumns(2, shape, 1, 1));
            Assert.Equal("B", Assert.Single(f.Table().Snapshot.Columns).Name);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.DeleteTableColumns(2, shape, 1, 1));
        },
        ["MergeTableCells"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.MergeTableCells(2, shape, 2, 1, 3, 2));
            Assert.Equal(new PulseOffice.Document.Embedding.TableMerge(0, 0, 2, 2), Assert.Single(f.Table().Merges));
            Assert.Throws<ArgumentException>(() => f.Facade.MergeTableCells(2, shape, 2, 1, 2, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.MergeTableCells(2, shape, 3, 1, 2, 1));
        },
        ["SplitTableCell"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            f.Facade.MergeTableCells(2, shape, 2, 1, 2, 2);
            Assert.True(f.Facade.SplitTableCell(2, shape, 2, 2));
            Assert.Empty(f.Table().Merges);
            Assert.Throws<ArgumentException>(() => f.Facade.SplitTableCell(2, shape, 2, 2));
        },
        ["SetTableCellRuns"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableCellRuns(2, shape, 2, 1, """[{"text":"Tot ","bold":true},{"text":"42","color":"#DC2626","fontSize":14}]"""));
            var text = Assert.Single(f.Table().CellTexts);
            Assert.Equal("Tot 42", text.PlainText);
            Assert.True(text.Paragraphs[0].Runs[0].Bold);
            Assert.Equal("#DC2626", text.Paragraphs[0].Runs[1].TextHex);
            Assert.Equal("Tot 42", f.Table().Snapshot.Rows[0][0]);
            Assert.Throws<ArgumentException>(() => f.Facade.SetTableCellRuns(2, shape, 2, 1, "[{\"bold\":true}]"));
            Assert.Throws<ArgumentException>(() => f.Facade.SetTableCellRuns(2, shape, 2, 1, "{"));
        },
        ["SetTableCellFill"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableCellFill(2, shape, 1, 1, 2, 2, "#FFEEDD"));
            Assert.Equal(4, f.Table().CellFormats.Count(format => format.Look?.FillHex == "#FFEEDD"));
            Assert.Throws<ArgumentException>(() => f.Facade.SetTableCellFill(2, shape, 1, 1, 1, 1, "x"));
        },
        ["SetTableCellBorders"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableCellBorders(2, shape, 2, 1, 2, 1, "#000000", 1.5));
            var look = f.Table().CellFormats.Single(format => format.Row == 0 && format.Column == 0).Look!;
            Assert.Equal(new PulseOffice.Document.Embedding.TableBorderLine("#000000", 1.5), look.Top);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetTableCellBorders(2, shape, 2, 1, 2, 1, "#000000", -1));
        },
        ["SetTableCellMargins"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableCellMargins(2, shape, 2, 2, 2, 2, 1, 2, 3, 4));
            Assert.Equal(new PulseOffice.Document.Embedding.TableCellMargins(1, 2, 3, 4), f.Table().CellFormats.Single(format => format.Row == 0 && format.Column == 1).Margins);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.SetTableCellMargins(2, shape, 2, 2, 2, 2, 200, 0, 0, 0));
        },
        ["SetTableCellDirection"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableCellDirection(2, shape, 3, 1, 3, 1, "Up"));
            Assert.Equal(PulseOffice.Document.Embedding.CellTextDirection.Up, f.Table().CellFormats.Single(format => format.Row == 1 && format.Column == 0).Direction);
            Assert.Throws<ArgumentException>(() => f.Facade.SetTableCellDirection(2, shape, 3, 1, 3, 1, "Diagonal"));
        },
        ["SetTableStyle"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableStyle(2, shape, "boxListBlue"));
            Assert.Equal("#2563EB", f.Table().Style.AccentHex);
            Assert.Contains("academic", Assert.Throws<ArgumentException>(() => f.Facade.SetTableStyle(2, shape, "nessuno")).Message);
        },
        ["SetTableBanding"] = f =>
        {
            f.AddTable();
            var shape = f.Deck.Slides[1].Elements.Count;
            Assert.True(f.Facade.SetTableBanding(2, shape, false, false, true, true, false, true));
            var style = f.Table().Style;
            Assert.False(style.HeaderRow);
            Assert.True(style.BandedColumns && style.FirstColumn && style.LastRow);
            f.ReadOnly(() => f.Facade.SetTableBanding(2, shape, true, true, false, false, false, false));
        },
        ["InsertImage"] = f =>
        {
            var path = f.File("logo.png", [0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
            Assert.Throws<PulseOffice.Scripting.ScriptPermissionException>(() => f.Facade.InsertImage(2, path));
            var shape = f.Reading(() => f.Facade.InsertImage(2, path));
            Assert.Equal(f.Deck.Slides[1].Elements.Count, shape);
            Assert.IsType<PulseOffice.Drawing.Assets.RasterImageObject>(f.Deck.Slides[1].Elements.OfType<ObjectElement>().Single().Content);
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertImage(2, "logo.png")));
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertImage(2, f.File("nota.exe", [1]))));
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertImage(2, f.File("rotto.png", [1, 2]))));
            f.ReadOnly(() => f.Reading(() => f.Facade.InsertImage(2, path)));
        },
        ["InsertChart"] = f =>
        {
            var path = f.File("vendite.csv", System.Text.Encoding.UTF8.GetBytes("Mese,Nord,Sud\nGen,1,2\nFeb,3.5,4\n"));
            var shape = f.Reading(() => f.Facade.InsertChart(2, path, "Line"));
            var chart = (PulseOffice.Charts.ChartDefinition)((ObjectElement)f.Deck.Slides[1].InZOrder().ElementAt(shape - 1)).Content;
            Assert.Equal(PulseOffice.Charts.ChartType.Line, chart.Type);
            Assert.Equal(["Gen", "Feb"], chart.InlineData!.Categories);
            Assert.Equal([3.5, 4], chart.InlineData.Series.Select(series => series.Values[1]));
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertChart(2, path, "Torta")));
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertChart(2, f.File("x.csv", System.Text.Encoding.UTF8.GetBytes("A,B\nx,uno\n")), "Line")));
            Assert.Throws<PulseOffice.Scripting.ScriptPermissionException>(() => f.Facade.InsertChart(2, path, "Line"));
        },
        ["InsertMedia"] = f =>
        {
            var path = f.File("suono.mp3", [1, 2, 3]);
            var shape = f.Reading(() => f.Facade.InsertMedia(2, path));
            var media = f.Deck.Slides[1].Elements.OfType<MediaElement>().Single();
            Assert.Equal("audio/mpeg", media.MimeType);
            Assert.Equal(MediaKind.Audio, media.Kind);
            Assert.True(shape >= 1);
            Assert.Throws<PulseOffice.Scripting.ScriptPermissionException>(() => f.Facade.InsertMedia(2, path));
            Assert.Throws<ArgumentException>(() => f.Reading(() => f.Facade.InsertMedia(2, f.File("x.png", [1]))));
        },
        ["InsertTable"] = f =>
        {
            var shape = f.Facade.InsertTable(2, 3, 4);
            var table = (PulseOffice.Document.Embedding.DataTableObject)((ObjectElement)f.Deck.Slides[1].InZOrder().ElementAt(shape - 1)).Content;
            Assert.Equal((2, 4), (table.Snapshot.Rows.Count, table.Snapshot.Columns.Count));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.InsertTable(2, 0, 4));
            f.ReadOnly(() => f.Facade.InsertTable(2, 2, 2));
        },
        ["AddTextBox"] = f =>
        {
            var shape = f.Facade.AddTextBox(2, "uno\ndue", 1, 2, 8, 2);
            var box = (TextElement)f.Deck.Slides[1].InZOrder().ElementAt(shape - 1);
            Assert.Equal("uno\ndue", box.Text.PlainText);
            Assert.Equal(PulseOffice.Foundation.Units.Twip.FromCentimeters(2), box.Bounds.Top);
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Facade.AddTextBox(2, "x", 1, 1, 0, 1));
            f.ReadOnly(() => f.Facade.AddTextBox(2, "x", 1, 1, 1, 1));
        },
        ["AddShape"] = f =>
        {
            var shape = f.Facade.AddShape(2, "Ellipse", 1, 1, 4, 3);
            var drawn = (PulseOffice.Drawing.Shapes.ShapeObject)((ObjectElement)f.Deck.Slides[1].InZOrder().ElementAt(shape - 1)).Content;
            Assert.Equal(PulseOffice.Drawing.Shapes.ShapeKind.Ellipse, drawn.Shape);
            Assert.Throws<ArgumentException>(() => f.Facade.AddShape(2, "Blob", 1, 1, 4, 3));
            f.ReadOnly(() => f.Facade.AddShape(2, "Rectangle", 1, 1, 4, 3));
        },
    };

    private static int Film(Fixture f)
    {
        f.Actions.InsertMedia(f.Deck.Slides[1], new MediaElement { Id = "film", Kind = MediaKind.Video, Data = [1], MimeType = "video/mp4" });
        return f.Deck.Slides[1].InZOrder().ToList().FindIndex(element => element.Id == "film") + 1;
    }

    [Fact]
    public void Ogni_membro_del_catalogo_di_Deck_ha_il_suo_caso()
    {
        var members = new DeckScriptApi().Roots.Single().Members.Select(member => member.Member).ToList();

        Assert.Empty(members.Except(Cases.Keys));
        Assert.Empty(Cases.Keys.Except(members));
    }

    [Fact]
    public void Ogni_membro_di_Deck_da_errore_chiaro_sugli_argomenti_sbagliati_ed_effetto_sui_giusti()
    {
        var failures = new List<string>();
        foreach (var member in new DeckScriptApi().Roots.Single().Members)
        {
            try
            {
                Cases[member.Member](new Fixture());
            }
            catch (Exception failure)
            {
                failures.Add($"{member.Member}: {failure.Message}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
    public static TheoryData<string> Engines() => new("javascript", "python");

    [Theory]
    [MemberData(nameof(Engines))]
    public async Task A_macro_reads_and_edits_slides_backgrounds_and_drawn_shape_runs(string language)
    {
        var fixture = new Fixture();
        fixture.Actions.InsertObject(fixture.Deck.Slides[1], new ObjectElement
        {
            Id = "drawn",
            ZOrder = 50,
            Content = new PulseOffice.Drawing.Shapes.ShapeObject
            {
                Id = "shape",
                Shape = PulseOffice.Drawing.Shapes.ShapeKind.Rectangle,
                Text = "Plain bold",
                Runs = [new PulseOffice.Drawing.Shapes.ShapeTextRun("Plain "), new PulseOffice.Drawing.Shapes.ShapeTextRun("bold") { Bold = true }],
            },
        });
        var source = language == "javascript"
            ? """
              deck.SetTitle(1, 'Hello');
              deck.SetBackgroundColor(1, '#123456');
              if (JSON.parse(deck.Background(1)).color !== '#123456') throw new Error('background');
              const drawn = JSON.parse(deck.Shapes(2)).find(s => s.content && s.content.paragraphs);
              if (!drawn.content.paragraphs[0].runs.some(r => r.bold && r.text === 'bold')) throw new Error('runs');
              if (JSON.parse(deck.Transition(1)).kind === undefined) throw new Error('transition');
              """
            : """
              deck.SetTitle(1, 'Hello')
              deck.SetBackgroundColor(1, '#123456')
              if '"color":"#123456"' not in deck.Background(1): raise Exception('background')
              if '"bold":true' not in deck.Shapes(2): raise Exception('runs')
              if '"kind"' not in deck.Transition(1): raise Exception('transition')
              """;
        PulseOffice.Scripting.IScriptEngine engine = language == "javascript"
            ? new PulseOffice.Scripting.JavaScript.JavaScriptEngine()
            : new PulseOffice.Scripting.Python.IronPythonScriptEngine();

        var result = await engine.ExecuteAsync(source, new PulseOffice.Scripting.ScriptContext
        {
            Module = PulseOffice.Foundation.Modules.ModuleKind.Presentations,
            Globals = new Dictionary<string, object> { ["deck"] = fixture.Facade },
            Permissions = PulseOffice.Scripting.ScriptPermissions.Sandboxed with { AllowsUnsandboxedEngines = true },
        }, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        Assert.Equal("Hello", fixture.Deck.Slides[0].Placeholder(PlaceholderRole.Title)!.Text.PlainText);
        Assert.Equal("#123456", fixture.Deck.Slides[0].BackgroundFill!.ColorHex);
    }
}
