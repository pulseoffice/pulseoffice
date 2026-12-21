using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PulseOffice.Document.Forms;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using PulseOffice.Formats.Packaging;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class FormListEntriesTests
{
    private const string Listbox = "<form:listbox form:name='Elenco' xml:id='c1' form:id='c1' form:dropdown='true' form:size='5'><form:option form:label='Rosso'/><form:option form:label='Verde' form:current-selected='true'/></form:listbox>";

    private readonly XNamespace _form = OdfPackage.Namespaces.Form;

    private static FormControlObject Combo(string id) => new()
    {
        Id = id,
        ControlKind = FormControlKind.ComboBox,
        Properties = new FormControlProperties { Name = id, Items = ["Alfa", "Beta"], Dropdown = true, HelpText = "aiuto", Value = new FormControlValue { Text = "Beta", SelectedIndices = [1] } },
    };

    private static FormControlObject List(string id) => new()
    {
        Id = id,
        ControlKind = FormControlKind.ListBox,
        Properties = new FormControlProperties { Name = id, Items = ["Uno", "Due", "Tre"], Dropdown = true, DropdownLines = 4, MultiSelect = true, Value = new FormControlValue { SelectedIndices = [0, 2] } },
    };

    private static MemoryStream HandWritten(string combo)
    {
        var content = "<office:document-content xmlns:office='urn:oasis:names:tc:opendocument:xmlns:office:1.0' xmlns:text='urn:oasis:names:tc:opendocument:xmlns:text:1.0'"
            + " xmlns:form='urn:oasis:names:tc:opendocument:xmlns:form:1.0' xmlns:draw='urn:oasis:names:tc:opendocument:xmlns:drawing:1.0' xmlns:svg='urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0'"
            + " office:version='1.3'><office:body><office:text><office:forms form:automatic-focus='true' form:apply-design-mode='false'><form:form form:name='F'>" + Listbox + combo
            + "</form:form></office:forms><text:p><draw:control text:anchor-type='as-char' svg:width='5cm' svg:height='0.7cm' draw:control='c1'/><draw:control text:anchor-type='as-char' svg:width='5cm' svg:height='0.7cm' draw:control='c2'/></text:p></office:text></office:body></office:document-content>";
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Entry(string name, string text)
            {
                using var target = archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
                target.Write(Encoding.UTF8.GetBytes(text));
            }
            Entry("mimetype", "application/vnd.oasis.opendocument.text");
            Entry("content.xml", content);
            Entry("META-INF/manifest.xml", "<manifest:manifest xmlns:manifest='urn:oasis:names:tc:opendocument:xmlns:manifest:1.0' manifest:version='1.3'><manifest:file-entry manifest:full-path='/' manifest:media-type='application/vnd.oasis.opendocument.text'/><manifest:file-entry manifest:full-path='content.xml' manifest:media-type='text/xml'/></manifest:manifest>");
        }
        stream.Position = 0;
        return stream;
    }

    private static TextDocument ReadText(Stream stream)
    {
        var result = new OdtReader().Read(stream);
        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics));
        return result.Value!;
    }

    private static FormControlProperties Control(TextDocument document, string name) =>
        document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).OfType<FormControlObject>()
            .Single(control => control.Properties.Name == name).Properties;

    [Theory]
    [InlineData("item")]
    [InlineData("option")]
    public void A_hand_written_combo_box_keeps_its_entries_through_a_save(string element)
    {
        var combo = $"<form:combobox form:name='Combo' xml:id='c2' form:id='c2' form:dropdown='true'><form:{element} form:label='Alfa'/><form:{element} form:label='Beta'/></form:combobox>";
        var document = ReadText(HandWritten(combo));
        using var saved = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, saved).Succeeded);

        AssertStandard(saved);
        saved.Position = 0;
        foreach (var read in new[] { document, ReadText(saved) })
        {
            Assert.Equal(["Alfa", "Beta"], Control(read, "Combo").Items);
            var list = Control(read, "Elenco");
            Assert.Equal(["Rosso", "Verde"], list.Items);
            Assert.Equal([1], list.Value.SelectedIndices);
            Assert.True(list.Dropdown);
            Assert.Equal(5, list.DropdownLines);
        }
    }

    [Fact]
    public void Spreadsheet_lists_cross_the_file_with_standard_entries()
    {
        var workbook = Workbook.CreateDefault();
        foreach (var (control, row) in new[] { (Combo("combo"), 1), (List("list"), 5) })
            workbook.Sheets[0].Objects.Add(new PlacedObject { Id = control.Id, Anchor = new CellAddress(row, 0), Size = Size(), Content = control });
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);

        AssertStandard(stream);
        stream.Position = 0;
        AssertKept(new OdsReader().Read(stream).Value!.Sheets[0].Objects.Select(placed => placed.Content).OfType<FormControlObject>());
    }

    [Fact]
    public void Presentation_lists_cross_the_file_with_standard_entries()
    {
        var themes = new ThemeCatalog();
        var masters = new MasterFactory();
        var theme = themes.Find("Light")!;
        var master = masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        var slide = new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank);
        deck.AddExisting(slide);
        foreach (var control in new[] { Combo("combo"), List("list") })
            slide.Add(new ObjectElement { Id = control.Id, Bounds = new DocumentRect(new Twip(500), new Twip(500), new Twip(2500), new Twip(700)), Content = control });
        using var stream = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, stream).Succeeded);

        AssertStandard(stream);
        stream.Position = 0;
        AssertKept(new OdpReader(themes, masters).Read(stream).Value!.Slides[0].Elements.OfType<ObjectElement>().Select(element => element.Content).OfType<FormControlObject>());
    }

    [Fact]
    public void A_list_box_without_the_standard_attribute_stays_an_open_list()
    {
        var document = ReadText(HandWritten("<form:listbox form:name='Aperto' xml:id='c2' form:id='c2'><form:properties><form:property form:property-name='Dropdown' office:value-type='boolean' office:boolean-value='true'/></form:properties><form:option form:label='A'/></form:listbox>"));

        Assert.False(Control(document, "Aperto").Dropdown);
    }

    private static DocumentSize Size() => new(Twip.FromCentimeters(4), Twip.FromCentimeters(1));

    private static void AssertKept(IEnumerable<FormControlObject> controls)
    {
        var read = controls.ToDictionary(control => control.Properties.Name, control => control.Properties);
        Assert.Equal(["Alfa", "Beta"], read["combo"].Items);
        Assert.Equal("Beta", read["combo"].Value.Text);
        Assert.Equal([1], read["combo"].Value.SelectedIndices);
        Assert.Equal(["Uno", "Due", "Tre"], read["list"].Items);
        Assert.Equal([0, 2], read["list"].Value.SelectedIndices);
        Assert.True(read["list"].MultiSelect);
        Assert.True(read["list"].Dropdown);
        Assert.Equal(4, read["list"].DropdownLines);
    }

    private void AssertStandard(MemoryStream stream)
    {
        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, true);
        using var content = archive.GetEntry("content.xml")!.Open();
        var document = XDocument.Load(content);
        var combo = document.Descendants(_form + "combobox").Single();
        Assert.Equal(["Alfa", "Beta"], combo.Elements(_form + "item").Select(item => item.Attribute(_form + "label")!.Value));
        Assert.Empty(combo.Elements(_form + "option"));
        Assert.Equal(_form + "properties", combo.Elements().First().Name);
        Assert.NotEmpty(document.Descendants(_form + "listbox").Single().Elements(_form + "option"));
    }
}
