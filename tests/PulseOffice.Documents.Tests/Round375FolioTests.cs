using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Objects;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Revisions;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round375FolioTests
{
    private sealed class FixedAuthor : IRevisionAuthor
    {
        public RevisionSignature Sign() => new("Anna", new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    }

    private readonly ServiceProvider _services = new ServiceCollection().AddDocumentsModel().AddSingleton<IRevisionAuthor>(new FixedAuthor()).BuildServiceProvider();

    private static SectionBlock Dressed(string id) => new(id, "Parte", new BlockContainer([new ParagraphBlock(id + "p", "testo")]))
    {
        Background = 0xFFFFEE00,
        IndentLeft = new Twip(300),
        IndentRight = new Twip(200),
        StartsInNextColumn = true,
        CollectsEndnotes = true,
        Hidden = true,
        LinkedFile = "capitolo.odt",
    };

    private static void AssertDressed(SectionBlock section)
    {
        Assert.Equal(0xFFFFEE00u, section.Background);
        Assert.Equal(new Twip(300), section.IndentLeft);
        Assert.Equal(new Twip(200), section.IndentRight);
        Assert.True(section.StartsInNextColumn);
        Assert.True(section.CollectsEndnotes);
        Assert.True(section.Hidden);
    }

    [Fact]
    public void Unlinking_a_subdocument_removes_only_the_link()
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Body.Add(Dressed("s375"));

        _services.GetRequiredService<ISubdocuments>().Unlink(document, new UndoStack(), "s375");

        var section = Assert.Single(document.Body.Blocks.OfType<SectionBlock>());
        Assert.Null(section.LinkedFile);
        AssertDressed(section);
    }

    [Fact]
    public void A_pasted_section_keeps_every_setting()
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        var fragment = new DocumentFragment(new BlockContainer([Dressed("s375")]), document.Styles.Clone(), [], [], []);

        var copy = (SectionBlock)_services.GetRequiredService<IFragmentRemapper>().Remap(document, fragment).Blocks[0];

        AssertDressed(copy);
        Assert.Equal("capitolo.odt", copy.LinkedFile);
    }

    [Fact]
    public void Pasted_linked_frames_form_their_own_chain()
    {
        var document = _services.GetRequiredService<ITextDocumentFactory>().Create();
        document.Objects.Add(Frame("o1", "Primo", "Secondo"));
        document.Objects.Add(Frame("o2", "Secondo", "Terzo"));
        document.Objects.Add(Frame("o3", "Terzo", null));
        var anchor = ((ParagraphBlock)document.Body[0]).Id;
        var fragment = new DocumentFragment(new BlockContainer([new ParagraphBlock("p375", "x")]), document.Styles.Clone(), [], [],
            [Frame("o1", "Primo", "Secondo", anchor), Frame("o2", "Secondo", "Fuori", anchor)]);

        var objects = _services.GetRequiredService<IFragmentRemapper>().Remap(document, fragment).Objects;

        var head = (TextBoxContent)objects[0].Content;
        Assert.Equal(objects[1].Name, head.NextFrameName);
        Assert.NotEqual("Secondo", head.NextFrameName);
        Assert.Null(((TextBoxContent)objects[1].Content).NextFrameName);
    }

    private static AnchoredObject Frame(string id, string name, string? next, string anchor = "p0") =>
        new(id, new ParagraphAnchor(anchor), new TextBoxContent(new BlockContainer([new ParagraphBlock(id + "t", string.Empty)])) { NextFrameName = next },
            new DocumentSize(new Twip(1440), new Twip(1440))) { Name = name };
}
