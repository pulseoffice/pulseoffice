using Xunit;

namespace PulseOffice.Architecture.Tests;

public sealed class Round339PortalConnectionTests
{
    [Fact]
    public void The_portal_chooser_does_not_ask_the_unique_name_of_the_shared_autoconnect_bus()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        var source = File.ReadAllText(Path.Combine(directory!.FullName, "src", "PulseOffice.Platform.Linux", "XdgPortalFileChooser.cs"));

        Assert.DoesNotContain("DBusConnection.Session", source, StringComparison.Ordinal);
        Assert.Contains("new DBusConnection(", source, StringComparison.Ordinal);
    }
}
