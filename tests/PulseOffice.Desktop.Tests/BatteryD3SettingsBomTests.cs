using PulseOffice.Desktop.Startup;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class BatteryD3SettingsBomTests
{
    [Fact]
    public void A_settings_file_written_with_a_byte_order_mark_is_still_read()
    {
        var file = Path.Combine(PulseOffice.Testing.TestTemp.Root, $"pulse-bom-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, "{\"ui.theme\":\"dark\"}", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        try
        {
            Assert.Equal("dark", new SettingsFileText(file).Read("ui.theme"));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
