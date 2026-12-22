using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round354PivotDeferTimingTests
{
    [Fact]
    public void Update_later_is_judged_by_the_pivot_time_alone()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "PulseOffice.Sheets.UI", "PivotFieldPanel.cs"));

        Assert.Contains("_cost.Slow(_target.LastPivotTime)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Stopwatch", source, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "PulseOffice.slnx"))) folder = folder.Parent;
        return folder!.FullName;
    }
}
