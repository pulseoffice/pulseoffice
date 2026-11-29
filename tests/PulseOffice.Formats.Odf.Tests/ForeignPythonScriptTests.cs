using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using PulseOffice.Document.Forms;
using PulseOffice.Formats.Packaging;
using PulseOffice.Sheets;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class ForeignPythonScriptTests
{
    [Fact]
    public void A_python_script_stored_by_another_suite_becomes_a_python_macro()
    {
        using var stream = new MemoryStream();
        new OdsWriter().Write(Workbook.CreateDefault(), stream);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
        {
            using (var script = new StreamWriter(archive.CreateEntry("Scripts/python/script1.py").Open(), new UTF8Encoding(false)))
                script.Write("def run_0(*args):\n    pass\n");
            var entry = archive.GetEntry("META-INF/manifest.xml")!;
            XDocument manifest;
            using (var input = entry.Open()) manifest = XDocument.Load(input);
            var ns = OdfPackage.Namespaces.Manifest;
            manifest.Root!.Add(new XElement(ns + "file-entry", new XAttribute(ns + "full-path", "Scripts/python/script1.py"), new XAttribute(ns + "media-type", "")));
            entry.Delete();
            using var output = archive.CreateEntry("META-INF/manifest.xml").Open();
            manifest.Save(output);
        }
        stream.Position = 0;

        var macro = Assert.Single(new OdsReader().Read(stream).Value!.Macros.All);

        Assert.Equal("script1", macro.Name);
        Assert.Equal(MacroLanguage.Python, macro.Language);
        Assert.Contains("def run_0", macro.Source, StringComparison.Ordinal);
    }
}
