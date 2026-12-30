using System.Xml.Linq;
using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class SqlServerNetworkLayerTests
{
    private const string NativeLibrary = "Microsoft.Data.SqlClient.SNI.runtime";

    [Fact]
    public void The_app_uses_the_managed_network_layer_on_windows()
    {
        var option = Desktop().Descendants("RuntimeHostConfigurationOption")
            .Single(element => (string?)element.Attribute("Include") == "Switch.Microsoft.Data.SqlClient.UseManagedNetworkingOnWindows");

        Assert.Equal("true", (string?)option.Attribute("Value"));
    }

    [Fact]
    public void The_proprietary_network_library_is_not_shipped()
    {
        var reference = Desktop().Descendants("PackageReference")
            .Single(element => (string?)element.Attribute("Include") == NativeLibrary);

        Assert.Equal("all", (string?)reference.Attribute("ExcludeAssets"));
    }

    private static XDocument Desktop() =>
        XDocument.Load(Path.Combine(Root(), "src", "PulseOffice.Desktop", "PulseOffice.Desktop.csproj"));

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "PulseOffice.slnx"))) folder = folder.Parent;
        return folder!.FullName;
    }
}
