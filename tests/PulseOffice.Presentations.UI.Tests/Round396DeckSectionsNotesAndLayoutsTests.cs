using PulseOffice.Document.Commands;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round396DeckSectionsNotesAndLayoutsTests
{
    private readonly Presentation _deck = new();
    private readonly UndoStack _history = new();
    private readonly DeckActions _actions;

    public Round396DeckSectionsNotesAndLayoutsTests()
    {
        _deck.Master = new MasterFactory().CreateStandard(_deck.Theme);
        for (var i = 0; i < 4; i++) _deck.AddExisting(new SlideFactory().Create(_deck.NextId(), _deck.Master, SlideLayout.Blank));
        _deck.Slides[0].SectionName = "A";
        _deck.Slides[2].SectionName = "B";
        _actions = new DeckActions(_deck, _history, new SlideFactory(), new FakeTextCatalog());
    }

    [Fact]
    public void A_section_moves_down_with_its_slides_in_one_undo_step()
    {
        var order = _deck.Slides.ToList();
        Assert.True(_actions.Sections.CanMove(0, 1));
        Assert.Equal(2, _actions.Sections.SlidesIn(order[0]));

        _actions.Sections.Move(_actions.Sections.IndexAt(order[1]), 1);

        Assert.Equal(new[] { order[2], order[3], order[0], order[1] }, _deck.Slides);
        Assert.Equal("B", _deck.Slides[0].SectionName);
        Assert.Equal("A", _deck.Slides[2].SectionName);
        _history.Undo();
        Assert.Equal(order, _deck.Slides);
    }

    [Fact]
    public void A_section_is_removed_with_its_slides_and_leaves_no_empty_section()
    {
        var kept = _deck.Slides.Take(2).ToList();

        _actions.Sections.RemoveWithSlides(_deck.Slides[2]);

        Assert.Equal(kept, _deck.Slides);
        Assert.Empty(_deck.EmptySections);
        Assert.Single(_history.DoneDescriptions);
        _history.Undo();
        Assert.Equal(4, _deck.Slides.Count);
        Assert.Equal("B", _deck.Slides[2].SectionName);
    }

    [Fact]
    public void Typed_notes_are_undone_word_by_word_and_a_list_alone()
    {
        var slide = _deck.Slides[0];
        void Type(string text) => _actions.TypeNotes(slide, new RichText(PlaceholderRole.Body, [new TextParagraph(text)]), new NotesTyping(slide.Id, text.EndsWith(' ')));

        Type("a");
        Type("ab");
        Type("ab ");
        Type("ab c");
        _actions.SetNotes(slide, new RichText(PlaceholderRole.Body, [new TextParagraph("ab c") { Numbered = true }]));

        _history.Undo();
        Assert.False(slide.NotesText.Paragraphs[0].Numbered);
        Assert.Equal("ab c", slide.NotesText.PlainText);
        _history.Undo();
        Assert.Equal("ab ", slide.NotesText.PlainText);
        _history.Undo();
        Assert.True(slide.NotesText.IsEmpty);
    }

    [Fact]
    public void Layout_placeholders_layouts_and_master_objects_are_edited_as_undoable_steps()
    {
        var master = _deck.Master;
        var layout = master.Template(SlideLayout.TitleOnly);

        _actions.Layouts.AddPlaceholder(master, layout.Id, PlaceholderRole.Picture);
        Assert.Equal(PlaceholderRole.Picture, _deck.Master.Template(SlideLayout.TitleOnly).Placeholders[^1].Role);
        _actions.Layouts.RemovePlaceholder(_deck.Master, layout.Id, _deck.Master.Template(SlideLayout.TitleOnly).Placeholders.Count - 1);
        Assert.Equal(layout.Placeholders.Count, _deck.Master.Template(SlideLayout.TitleOnly).Placeholders.Count);

        var created = _actions.Layouts.NewLayout(_deck.Master, "Logo")!;
        Assert.Contains(_deck.Master.Layouts, each => each.Id == created.Id);
        _actions.Layouts.SetHideMasterObjects(_deck.Master, created.Id, true);
        Assert.True(_deck.Master.Layouts.Single(each => each.Id == created.Id).HideMasterObjects);

        var logo = new ObjectElement { Id = "logo", Content = new PulseOffice.Drawing.Shapes.ShapeObject { Id = "logo", Shape = PulseOffice.Drawing.Shapes.ShapeKind.Ellipse } };
        _actions.Layouts.SetMasterObjects(_deck.Master, [.. _deck.Master.Objects, logo], "deck.action.insertMasterObject");
        Assert.Contains(_deck.Master.Objects, element => element.Id == "logo");

        for (var i = 0; i < 5; i++) _history.Undo();
        Assert.Same(master, _deck.Master);
    }
}
