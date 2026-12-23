using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Protection;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Pages;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round363FolioTests
{
    private readonly Fixture _f = new();

    private sealed class NoFacts : IFieldLayoutFacts
    {
        public string? PageOf(string paragraphId) => "1";

        public string? NoteCitation(string noteId) => null;

        public string? ListLabel(string paragraphId) => null;

        public int? PageCount => 1;
    }

    private StyleEditing Styles() => new(new StyleReferences(_f.Stories, _f.Tree), new FragmentRemapper(_f.Stories, _f.Tree, new PulseOffice.Documents.Objects.FrameChains()));

    [Fact]
    public void A_landscape_page_style_is_made_from_the_current_one_when_the_document_has_none()
    {
        _f.Document.Styles.Page.Remove(DefaultStyleNames.Landscape);
        var current = _f.Document.Styles.Page.Find(_f.Document.InitialPageStyle)!;
        current.Margins = PulseOffice.Foundation.Units.Margins.Uniform(PulseOffice.Foundation.Units.Twip.FromCentimeters(3));

        var name = new LandscapePageStyles(Styles()).Ensure(_f.Document, _f.History, _f.Document.InitialPageStyle);

        var made = _f.Document.Styles.Page.Find(name)!;
        Assert.Equal(PageOrientation.Landscape, made.Orientation);
        Assert.Equal(current.Margins, made.Margins);
        _f.History.Undo();
        Assert.False(_f.Document.Styles.Page.Contains(name));
    }

    [Fact]
    public void An_existing_landscape_style_is_reused()
    {
        var name = new LandscapePageStyles(Styles()).Ensure(_f.Document, _f.History, _f.Document.InitialPageStyle);

        Assert.Equal(DefaultStyleNames.Landscape, name);
        Assert.False(_f.History.CanUndo);
    }

    [Fact]
    public void A_table_of_contents_at_the_start_of_a_page_style_takes_that_page_start()
    {
        _f.Type("Premessa", "Testo");
        _f.Paragraph(0).Content = _f.Paragraph(0).Content with { PageStyleName = DefaultStyleNames.Landscape, PageNumberRestart = 1 };

        _f.IndexEditing.Insert(_f.Document, _f.History, _f.At(0, 0), new IndexDefinition(IndexKind.Contents), new NoFacts());

        var section = _f.IndexEditing.Indexes(_f.Document).Single();
        var first = _f.Tree.Paragraphs(section.Content).First();
        Assert.Equal(DefaultStyleNames.Landscape, first.Content.PageStyleName);
        Assert.Equal(1, first.Content.PageNumberRestart);
        Assert.Null(_f.Tree.Paragraphs(_f.Document.Body).Single(paragraph => paragraph.Text == "Premessa").Content.PageStyleName);
        _f.IndexEditing.Update(_f.Document, _f.History, new NoFacts());
        Assert.Equal(DefaultStyleNames.Landscape, _f.Tree.Paragraphs(_f.IndexEditing.Indexes(_f.Document).Single().Content).First().Content.PageStyleName);
    }

    [Fact]
    public void Editing_exceptions_let_their_paragraphs_be_edited_under_read_only_protection()
    {
        _f.Type("Chiuso", "Aperto", "Chiuso");
        var exceptions = new EditingExceptions(_f.Tree, _f.Stories, _f.Text);
        exceptions.Add(_f.Document, _f.History, new DocumentRange(_f.At(1, 0), _f.At(1, 6)));
        _f.Document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, null);
        var guard = new EditGuard(new GeneratedRegions(_f.Tree), _f.Trails, exceptions);

        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, _f.Paragraph(0).Id));
        Assert.Equal(EditVerdict.Allowed, guard.Check(_f.Document, _f.Paragraph(1).Id));
        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, _f.Paragraph(2).Id));
        Assert.NotNull(exceptions.Around(_f.Document, _f.At(1, 3)));
        exceptions.Remove(_f.Document, _f.History, exceptions.Around(_f.Document, _f.At(1, 3))!);
        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, _f.Paragraph(1).Id));
    }

    [Fact]
    public void A_typed_password_also_gives_a_word_key_that_matches_it()
    {
        var keys = new ProtectionKeys();
        var key = keys.Create("abc");

        Assert.Equal("SHA-512", key.Word!.Algorithm);
        Assert.Equal(100_000, key.Word.SpinCount);
        Assert.Equal(16, key.Word.Salt.Length);
        Assert.True(keys.Matches(key.Word, "abc"));
        Assert.False(keys.Matches(key.Word, "abd"));
    }

    [Fact]
    public void A_parenthesis_number_keeps_its_parenthesis()
    {
        _f.Type("1) primo");
        var formatter = new DocumentAutoFormat(new ParagraphAutoFormat([new NumberRule()]), _f.Editor, new ListEditing(_f.Stories, _f.Resolver), _f.Stories, Styles());

        formatter.Format(_f.Document, _f.History, _f.Paragraph(0), lists: true, borders: false);

        Assert.Equal(DocumentAutoFormat.ParenthesisNumbering, _f.Paragraph(0).Content.ListStyleName);
        Assert.Equal(")", _f.Document.Styles.List.Find(DocumentAutoFormat.ParenthesisNumbering)!.Level(0).Suffix);
    }

    [Theory]
    [InlineData("*bold* ", '*', 0, 5)]
    [InlineData("a _under_ ", '_', 2, 8)]
    public void Emphasis_markers_are_found_before_the_typed_boundary(string text, char marker, int open, int close)
    {
        var found = new EmphasisMarkers().Find(text, text.Length - 1);

        Assert.Equal(new EmphasisSpan(marker, open, close), found);
    }

    [Theory]
    [InlineData("2*3* ")]
    [InlineData("** ")]
    [InlineData("* a * ")]
    public void Arithmetic_and_lone_markers_are_not_emphasis(string text) =>
        Assert.Null(new EmphasisMarkers().Find(text, text.Length - 1));

    [Fact]
    public void Loading_styles_can_leave_page_styles_alone()
    {
        var source = new StyleSheet();
        source.Paragraph.Add(new ParagraphStyle("Caricato"));
        source.Page.Add(new PageStyle("Pagina caricata"));

        Styles().Load(_f.Document, _f.History, source, overwrite: false, StyleCategories.Text);

        Assert.True(_f.Document.Styles.Paragraph.Contains("Caricato"));
        Assert.False(_f.Document.Styles.Page.Contains("Pagina caricata"));
    }

    [Fact]
    public void A_regular_expression_replacement_reads_tab_and_paragraph_escapes()
    {
        var search = new DocumentSearch();
        var query = new SearchQuery("(Primo) (\\w+)", Regex: true);
        var match = Assert.Single(search.Matches([new SearchStory([new ParagraphBlock("p", "Primo risultato")])], query));

        Assert.Equal("risultato\tPrimo\n\\", search.Replacement(match, query, "$2\\t$1\\n\\\\"));
    }
}
