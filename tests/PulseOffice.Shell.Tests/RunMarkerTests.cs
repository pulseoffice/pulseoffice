using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Testing;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class RunMarkerTests
{
    [Theory]
    [InlineData("boot-1", "boot-1", true)]
    [InlineData("boot-1", "boot-2", false)]
    [InlineData(null, "boot-2", true)]
    [InlineData("boot-1", null, true)]
    public void Only_a_run_cut_short_while_the_machine_stayed_on_counts_as_a_crash(string? before, string? now, bool crashed)
    {
        using var folder = new TempFolder();
        Marker(folder, before).Begin();
        var next = Marker(folder, now);
        next.Begin();
        Assert.Equal(crashed, next.PreviousRunCrashed);
    }

    [Fact]
    public void The_machine_session_is_known_and_stable()
    {
        var session = new MachineSession(new RuntimeHostSystem());
        Assert.False(string.IsNullOrWhiteSpace(session.Identifier));
        Assert.DoesNotContain(' ', session.Identifier!);
        Assert.Equal(session.Identifier, new MachineSession(new RuntimeHostSystem()).Identifier);
    }

    private static FileRunMarker Marker(TempFolder folder, string? session) =>
        new(folder.File("running.marker"), NullLogger<FileRunMarker>.Instance, session);
}
