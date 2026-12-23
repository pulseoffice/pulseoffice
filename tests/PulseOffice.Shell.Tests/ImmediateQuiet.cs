using PulseOffice.Shell;

namespace PulseOffice.Shell.Tests;

internal sealed class ImmediateQuiet : IModalQuiet
{
    public Task WaitAsync(CancellationToken ct) => Task.CompletedTask;
}
