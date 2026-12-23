using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round397InjectedCharacterGuardTests
{
    private sealed class CountingGuard : IOpenXmlCharacterGuard
    {
        private readonly OpenXmlCharacterGuard _inner = new(new XmlTextCharacters());

        public int Watched { get; private set; }

        public int Cleaned { get; private set; }

        public void Watch(OpenXmlPackage package)
        {
            Watched++;
            _inner.Watch(package);
        }

        public void Clean(OpenXmlElement element)
        {
            Cleaned++;
            _inner.Clean(element);
        }
    }

    [Fact]
    public void The_xlsx_writer_uses_the_guard_it_is_given()
    {
        var guard = new CountingGuard();
        var workbook = new Workbook();
        workbook.AddSheet("A").SetValue(new CellAddress(0, 0), CellValue.Text("x\u0001"));
        using var stream = new MemoryStream();

        new XlsxWriter(new SignatureLineImage(), new VectorFallback(), guard).Write(workbook, stream);

        Assert.Equal(1, guard.Watched);
        Assert.True(guard.Cleaned > 0);
    }
}
