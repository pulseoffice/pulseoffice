using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round342GroupKeysTests
{
    [Fact]
    public void Group_and_ungroup_keys_follow_Excel()
    {
        var source = System.IO.File.ReadAllText(System.IO.Path.Combine(RepositoryRoot(), "src", "PulseOffice.Sheets.UI", "LedgerDataCommands.cs"));

        Assert.Contains("DefaultGesture = \"Alt+Shift+Right\"", source);
        Assert.Contains("DefaultGesture = \"Alt+Shift+Left\"", source);
    }

    private static string RepositoryRoot()
    {
        var folder = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !System.IO.File.Exists(System.IO.Path.Combine(folder.FullName, "PulseOffice.slnx"))) folder = folder.Parent;
        return folder!.FullName;
    }
}
