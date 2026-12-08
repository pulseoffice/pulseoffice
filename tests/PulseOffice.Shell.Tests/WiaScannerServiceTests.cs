using PulseOffice.Platform;
using PulseOffice.Platform.Windows;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class WiaScannerServiceTests
{
    private sealed class ScriptedProcess(params ProcessOutcome[] outcomes) : IExternalProcess
    {
        private readonly Queue<ProcessOutcome> _outcomes = new(outcomes);

        public int Runs { get; private set; }

        public Task<ProcessOutcome?> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string>? environment = null,
            string? input = null,
            CancellationToken ct = default)
        {
            Runs++;
            return Task.FromResult<ProcessOutcome?>(_outcomes.Dequeue());
        }
    }

    [Fact]
    public async Task Scanning_without_devices_says_no_scanner_is_connected_without_running_the_scan()
    {
        var processes = new ScriptedProcess(new ProcessOutcome(0, string.Empty, string.Empty));
        var scanner = new WiaScannerService(processes);

        var result = await scanner.ScanAsync(new ScanRequest { TargetPath = "scan.png" }, TestContext.Current.CancellationToken);

        Assert.Equal("SCAN004", result.Diagnostics[0].Code);
        Assert.Equal(1, processes.Runs);
    }
}
