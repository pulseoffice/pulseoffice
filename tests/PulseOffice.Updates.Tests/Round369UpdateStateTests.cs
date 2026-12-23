using PulseOffice.Updates;
using Xunit;

namespace PulseOffice.Updates.Tests;

public sealed class Round369UpdateStateTests : IDisposable
{
    private readonly string _home = PulseOffice.Testing.TestTemp.CreateFolder("pulse-r369-state-").FullName;

    public void Dispose() => Directory.Delete(_home, recursive: true);

    [Theory]
    [InlineData("42")]
    [InlineData("[]")]
    [InlineData("\"x\"")]
    [InlineData("null")]
    public void A_state_file_whose_root_is_not_an_object_reads_as_absent(string json)
    {
        var paths = new FixedPaths(_home);
        var path = paths.Configuration("update-state.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);

        var state = new JsonUpdateStateStore(paths).Load();

        Assert.Null(state.LastCheck);
        Assert.Null(state.StagedVersion);
    }
}
