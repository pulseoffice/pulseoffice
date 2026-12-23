using PulseOffice.Shell.About;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round373AboutLibrariesTests
{
    [Fact]
    public void About_credits_the_bundled_libraries_and_the_interface_font()
    {
        var libraries = new AboutDialog(null!, null!, null!, null!).Facts().Libraries;

        Assert.Contains(libraries, library => library is { Name: "Inter", Licence: "OFL-1.1" });
        Assert.Contains(libraries, library => library is { Name: "Jint", Licence: "BSD-2-Clause" });
        Assert.Contains(libraries, library => library is { Name: "IronPython", Licence: "Apache-2.0" });
    }
}
