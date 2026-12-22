using PulseOffice.Foundation.Modules;
using PulseOffice.Scripting.JavaScript;
using Xunit;

namespace PulseOffice.Scripting.Tests;

[Collection("scripting")]
public sealed class Round345JavaScriptMemoryTests
{
    private readonly JavaScriptEngine _engine = new();

    private static ScriptContext Context(TimeSpan timeout, long memory) => new()
    {
        Module = ModuleKind.Sheets,
        Globals = new Dictionary<string, object>(),
        Permissions = ScriptPermissions.Sandboxed with { Timeout = timeout, MaxMemoryBytes = memory },
    };

    [Fact]
    public async Task Garbage_of_a_long_loop_does_not_count_against_the_memory_limit()
    {
        var result = await _engine.ExecuteAsync("var s = 0; for (var i = 0; i < 300000; i++) { s += ('' + i).length; } s",
            Context(TimeSpan.FromSeconds(20), 4L * 1024 * 1024), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, string.Join("; ", result.Diagnostics.Select(d => d.Code + " " + d.Message)));
    }

    [Fact]
    public async Task A_cpu_loop_reaches_the_time_limit()
    {
        var result = await _engine.ExecuteAsync("var i = 0;\nwhile (true) { i++; }",
            Context(TimeSpan.FromMilliseconds(300), 4L * 1024 * 1024), TestContext.Current.CancellationToken);

        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("JS0002", diagnostic.Code);
    }
}
