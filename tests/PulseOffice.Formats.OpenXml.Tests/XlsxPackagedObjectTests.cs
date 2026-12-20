using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class XlsxPackagedObjectTests
{
    [Fact]
    public void Embedded_sounds_and_files_cross_xlsx()
    {
        var workbook = Workbook.CreateDefault();
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));
        workbook.Sheets[0].Objects.Add(new PlacedObject
        {
            Id = "s1",
            Anchor = new CellAddress(2, 1),
            Size = size,
            Anchoring = ObjectAnchoring.MoveAndSize,
            Content = new PackagedObject { Id = "s1", FileName = "tone.wav", MediaType = "audio/wav", Data = new byte[] { 1, 2, 3 }, Packaged = PackagedObjectKind.Media, ShownAsIcon = true },
        });
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX246");

        using var buffer = new MemoryStream();
        new XlsxWriter().Write(workbook, buffer);
        buffer.Position = 0;
        var placed = Assert.Single(new XlsxReader().Read(buffer).Value!.Sheets[0].Objects);

        var package = Assert.IsType<PackagedObject>(placed.Content);
        Assert.Equal("tone.wav", package.FileName);
        Assert.Equal("audio/wav", package.MediaType);
        Assert.Equal(new byte[] { 1, 2, 3 }, package.Data.ToArray());
        Assert.Equal(PackagedObjectKind.Media, package.Packaged);
        Assert.True(package.ShownAsIcon);
        Assert.Equal(new CellAddress(2, 1), placed.Anchor);
        Assert.Equal(ObjectAnchoring.MoveAndSize, placed.Anchoring);
        Assert.InRange(placed.Size.Width.Value, size.Width.Value - 20, size.Width.Value + 20);
    }
}
