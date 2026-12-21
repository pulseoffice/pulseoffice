using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class DropDownListControlTests
{
    [Fact]
    public void A_drop_down_list_box_becomes_the_native_drop_down_and_an_open_list_stays_a_list()
    {
        var workbook = Workbook.CreateDefault();
        foreach (var (name, row, dropdown) in new[] { ("closed", 1, true), ("open", 6, false) })
            workbook.Sheets[0].Objects.Add(new PlacedObject
            {
                Id = name,
                Anchor = new CellAddress(row, 0),
                Size = new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(1)),
                Content = new FormControlObject
                {
                    Id = name,
                    ControlKind = FormControlKind.ListBox,
                    Properties = new FormControlProperties { Name = name, SourceRange = "C1:C3", Dropdown = dropdown, Value = new FormControlValue { SelectedIndices = [1] } },
                },
            });
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;

        var read = new XlsxReader().Read(stream).Value!.Sheets[0].Objects.Select(placed => placed.Content).OfType<FormControlObject>().ToDictionary(control => control.Properties.Name);

        Assert.Equal(FormControlKind.ComboBox, read["closed"].ControlKind);
        Assert.True(read["closed"].Properties.Dropdown);
        Assert.Equal([1], read["closed"].Properties.Value.SelectedIndices);
        Assert.Equal(FormControlKind.ListBox, read["open"].ControlKind);
        Assert.False(read["open"].Properties.Dropdown);
    }
}
