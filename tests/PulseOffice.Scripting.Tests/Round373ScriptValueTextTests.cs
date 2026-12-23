using PulseOffice.Scripting;
using Xunit;

namespace PulseOffice.Scripting.Tests;

public sealed class Round373ScriptValueTextTests
{
    private readonly ScriptExecutionPermissions _run = new();

    [Fact]
    public void A_boolean_logged_from_javascript_is_written_as_javascript_writes_it()
    {
        using var scope = _run.Enter(ScriptPermissions.Sandboxed, CancellationToken.None, ScriptLanguage.JavaScript);

        Assert.Equal("true", new ScriptValueText(_run).Of(true));
    }

    [Fact]
    public void A_boolean_logged_from_python_keeps_the_python_spelling()
    {
        using var scope = _run.Enter(ScriptPermissions.Sandboxed, CancellationToken.None, ScriptLanguage.Python);

        Assert.Equal("False", new ScriptValueText(_run).Of(false));
    }
}
