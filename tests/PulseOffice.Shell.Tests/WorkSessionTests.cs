using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class WorkSessionTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-sessions").FullName;

    private string File => Path.Combine(_folder, "sessions.json");

    [Fact]
    public void Named_sessions_and_the_last_session_survive_a_new_store()
    {
        var store = new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance);
        store.RememberLast([["/a.odt", "/a.odt", "/b.ods"]]);
        store.Save(new WorkSession(" Report ", ["/a.odt"]));
        store.Save(new WorkSession("report", ["/c.odp"]));
        store.Save(new WorkSession("Budget", ["/b.ods"]));

        var reread = new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance);

        Assert.Equal(["/a.odt", "/b.ods"], reread.Last);
        Assert.Equal(["Budget", "report"], reread.Named.Select(session => session.Name));
        Assert.Equal(["/c.odp"], reread.Named[1].Paths);
        Assert.True(reread.Delete("BUDGET"));
        Assert.False(reread.Delete("Budget"));
    }

    [Fact]
    public void An_unreadable_file_starts_empty()
    {
        System.IO.File.WriteAllText(File, "{ not json");
        var store = new JsonWorkSessionStore(File, NullLogger<JsonWorkSessionStore>.Instance);
        Assert.Empty(store.Last);
        Assert.Empty(store.Named);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
