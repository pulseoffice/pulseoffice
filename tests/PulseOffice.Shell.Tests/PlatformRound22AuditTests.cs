using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using Xunit;

namespace PulseOffice.Shell.Tests;

public class PlatformRound22AuditTests
{
    private sealed class RecordingLaunch : IShellLaunch
    {
        public List<string> Targets { get; } = [];

        public OperationResult<bool> Launch(string target)
        {
            Targets.Add(target);
            return OperationResult<bool>.Ok(true);
        }
    }

    private sealed class RecordingProcess : IExternalProcess
    {
        public List<string> Arguments { get; } = [];

        public Task<ProcessOutcome?> RunAsync(string executable, IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string>? environment = null, string? input = null, CancellationToken ct = default)
        {
            Arguments.AddRange(arguments);
            return Task.FromResult<ProcessOutcome?>(new ProcessOutcome(0, string.Empty, string.Empty));
        }
    }

    private sealed class RecordingRunner : ISharingProcessRunner
    {
        public List<string> Arguments { get; } = [];

        public Task<OperationResult<bool>> RunAsync(string executable, IReadOnlyList<string> arguments, CancellationToken ct)
        {
            Arguments.AddRange(arguments);
            return Task.FromResult(OperationResult<bool>.Ok(true));
        }
    }

    private sealed class EveryExecutable : IExecutableLocator
    {
        public bool Exists(string executable) => true;
    }

    [Fact]
    public void ARelativeFileWhoseNameLooksLikeAnOptionReachesTheLauncherAsAFullPath()
    {
        var name = "-n-" + Guid.NewGuid().ToString("N") + ".txt";
        File.WriteAllText(name, "x");
        try
        {
            var launch = new RecordingLaunch();

            Assert.True(new ShellOpener(launch).OpenFile(name).Succeeded);
            Assert.True(Path.IsPathFullyQualified(Assert.Single(launch.Targets)));
        }
        finally
        {
            File.Delete(name);
        }
    }

    [Fact]
    public void OnlyHttpAndHttpsAddressesReachTheLauncher()
    {
        var launch = new RecordingLaunch();
        var opener = new ShellOpener(launch);

        Assert.False(opener.OpenUrl("file:///etc/passwd").Succeeded);
        Assert.False(opener.OpenUrl("javascript:alert(1)").Succeeded);
        Assert.True(opener.OpenUrl("https://example.org/a b").Succeeded);
        Assert.Single(launch.Targets);
    }

    [Fact]
    public void A_mailto_address_reaches_the_launcher_without_attachments()
    {
        var launch = new RecordingLaunch();

        Assert.True(new ShellOpener(launch).OpenUrl("mailto:prova@example.org?subject=Ciao&attach=/etc/passwd").Succeeded);

        Assert.Equal("mailto:prova@example.org?subject=Ciao", Assert.Single(launch.Targets));
    }

    private sealed class FailingLaunch : IShellLaunch
    {
        public OperationResult<bool> Launch(string target) => OperationResult<bool>.Ok(true);

        public Task<OperationResult<bool>> LaunchAsync(string target, CancellationToken ct = default) =>
            Task.FromResult(OperationResult<bool>.Fail(Diagnostic.Error("OPEN006", "xdg-open exited with 4")));
    }

    [Fact]
    public async Task Opening_a_web_address_reports_the_exit_code_of_the_system_opener()
    {
        var opened = await new ShellOpener(new FailingLaunch()).OpenUrlAsync("https://example.org", TestContext.Current.CancellationToken);

        Assert.Equal("OPEN006", Assert.Single(opened.Diagnostics).Code);
    }

    [Fact]
    public async Task XdgEmailNeverReceivesARecipientThatIsAMailtoUriOrAnOption()
    {
        var process = new RecordingProcess();

        await new XdgMailComposer(new EveryExecutable(), process).ComposeAsync(new MailDraft
        {
            To = ["mailto:a@example.org?attach=/etc/passwd", "--utf8", "ada@example.org"],
            Cc = ["b@example.org?attach=~/.ssh/id_rsa", "rossi@example.org"],
        }, TestContext.Current.CancellationToken);

        Assert.Contains("ada@example.org", process.Arguments);
        Assert.Contains("rossi@example.org", process.Arguments);
        Assert.DoesNotContain(process.Arguments, argument => argument.Contains("attach=", StringComparison.Ordinal));
        Assert.DoesNotContain("--utf8", process.Arguments);
    }

    [Fact]
    public async Task XdgEmailAttachmentsAndBluetoothFilesArePassedAsFullPaths()
    {
        var process = new RecordingProcess();
        await new XdgMailComposer(new EveryExecutable(), process).ComposeAsync(new MailDraft { Attachments = ["-x.pdf"] }, TestContext.Current.CancellationToken);
        Assert.True(Path.IsPathFullyQualified(process.Arguments[^1]));

        var runner = new RecordingRunner();
        await new BluetoothSendToSharing(runner, new EveryExecutable()).SendAsync(["-x.pdf"], TestContext.Current.CancellationToken);
        Assert.True(Path.IsPathFullyQualified(Assert.Single(runner.Arguments)));
    }
}
