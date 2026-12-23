using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round357WorkSessionWindowsTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-sessions-357").FullName;

    private string File => Path.Combine(_folder, "sessions.json");

    [Fact]
    public void The_last_session_keeps_which_window_held_each_document_and_reads_the_old_flat_list()
    {
        new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance).RememberLast([["/a.ods"], ["/b.odp", "/a.ods", "/c.odt"]]);

        var reread = new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance);

        Assert.Equal(2, reread.LastWindows.Count);
        Assert.Equal(["/b.odp", "/c.odt"], reread.LastWindows[1]);
        Assert.Equal(["/a.ods", "/b.odp", "/c.odt"], reread.Last);

        System.IO.File.WriteAllText(File, """{"last":["/x.odt"],"named":[]}""");
        Assert.Equal(["/x.odt"], Assert.Single(new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance).LastWindows));
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
