using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class OdsPackagedObjectTests
{
    [Fact]
    public void A_sound_in_a_sheet_crosses_ods()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Drawings");
        byte[] sound = [82, 73, 70, 70, 1, 2, 3, 4];
        sheet.Objects.Add(new PlacedObject
        {
            Id = "Sound",
            Anchor = new CellAddress(2, 1),
            Size = new DocumentSize(Twip.FromCentimeters(1), Twip.FromCentimeters(1)),
            ZOrder = 3,
            Content = new PackagedObject { Id = "Sound", Packaged = PackagedObjectKind.Media, FileName = "tone.wav", MediaType = "audio/wav", Data = sound },
        });
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;

        var back = new OdsReader().Read(stream).Value!.Sheets[0].Objects.Single();

        var packaged = Assert.IsType<PackagedObject>(back.Content);
        Assert.Equal(PackagedObjectKind.Media, packaged.Packaged);
        Assert.Equal("tone.wav", packaged.FileName);
        Assert.Equal(sound, packaged.Data.ToArray());
        Assert.Equal(new CellAddress(2, 1), back.Anchor);
        Assert.Equal(3, back.ZOrder);
    }
}
