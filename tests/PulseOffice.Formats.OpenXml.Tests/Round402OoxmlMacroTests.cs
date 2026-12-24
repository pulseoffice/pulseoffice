using PulseOffice.Document.Forms;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.OpenXml.Wordprocessing;
using PulseOffice.Presentations;
using PulseOffice.Security;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round402OoxmlMacroTests
{
    private static readonly DocumentMacro Python = new("Scrivi", MacroLanguage.Python, "sheet.Write(\"A1\", 1)\n");
    private static readonly DocumentMacro Script = new("Saluta", MacroLanguage.JavaScript, "app.Log(\"<ciao> & ]]> fine\");");

    private static void Store(IMacroLibrary library)
    {
        library.Store(Python);
        library.Store(Script);
    }

    private static void AssertKept(IMacroLibrary library)
    {
        Assert.Equal(Python, library.Find("Scrivi"));
        Assert.Equal(Script, library.Find("Saluta"));
    }

    [Fact]
    public void Macros_and_their_signature_cross_xlsx()
    {
        var workbook = Workbook.CreateDefault();
        Store(workbook.Macros);
        workbook.MacroSignature = new MacroSignature(new SignerIdentity("Ada", "CA", "AB12", DateTimeOffset.UnixEpoch), DateTimeOffset.UnixEpoch, "c2ln");
        using var buffer = new MemoryStream();
        Assert.True(new XlsxSpreadsheetWriter().Write(workbook, buffer).Succeeded);
        buffer.Position = 0;

        var read = new XlsxSpreadsheetReader().Read(buffer).Value!;

        AssertKept(read.Macros);
        Assert.Equal("c2ln", read.MacroSignature?.Value);
        Assert.Equal("Ada", read.MacroSignature?.Signer.Name);
    }

    [Fact]
    public void Macros_cross_docx()
    {
        var composer = new DocxComposer(new DirectFormatting(), new DefaultStyleSheetFactory());
        var document = new TextDocument();
        Store(document.Macros);
        using var buffer = new MemoryStream();
        Assert.True(composer.Writer(DocxFlavour.Document).Write(document, buffer).Succeeded);
        buffer.Position = 0;

        AssertKept(composer.Reader(DocxFlavour.Document).Read(buffer).Value!.Macros);
    }

    [Fact]
    public void Macros_cross_pptx()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Slate")!;
        var deck = new Presentation { Theme = theme, Master = masters.CreateStandard(theme), Size = SlideSize.Widescreen };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), deck.Master, SlideLayout.Blank));
        Store(deck.Macros);
        using var buffer = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;

        AssertKept(new PptxReader(themes, masters).Read(buffer).Value!.Macros);
    }
}
