using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Platform;
using PulseOffice.Scripting.CPython;
using Xunit;

namespace PulseOffice.Scripting.Tests;

public sealed class PythonEnvironmentTests : IDisposable
{
    private static readonly PythonRuntimeDescriptor Runtime = new()
    {
        Version = new Version(3, 13, 1),
        Home = "/python",
        LibraryPath = "/python/lib/libpython3.13.so",
        ExecutablePath = "/python/bin/python3",
        Architecture = RuntimeInformation.ProcessArchitecture,
    };

    private readonly string _root = Path.Combine(PulseOffice.Testing.TestTemp.Root, "environments-" + Guid.NewGuid().ToString("N"));
    private readonly FakeCommand _command = new();

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class FakeCommand : IPythonCommand
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Func<IReadOnlyList<string>, PythonCommandResult> Answer { get; set; } = _ => new PythonCommandResult(0, string.Empty, string.Empty);

        public Task<PythonCommandResult> RunAsync(string executable, IReadOnlyList<string> arguments, Action<string>? onLine = null, CancellationToken ct = default)
        {
            Calls.Add(arguments);
            var answer = Answer(arguments);
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(answer);
        }
    }

    private sealed class KnownPython : IPythonDiscovery, IPythonRuntimeLocator, IStandalonePythonStore, IPythonDownloadConsent
    {
        public string Root => string.Empty;

        public IProgress<ProvisioningProgress> Progress { get; } = new Progress<ProvisioningProgress>();

        public IReadOnlyList<PythonRuntimeDescriptor> DiscoverSystemInstallations() => [Runtime];

        public PythonRuntimeDescriptor? FindBest() => Runtime;

        public PythonDiscoveryResult Inspect(string executablePath) => new(Runtime with { ExecutablePath = executablePath });

        public PythonRuntimeDescriptor? Locate() => Runtime;

        public PythonRuntimeDescriptor? Base() => Runtime;

        public PythonRuntimeDescriptor? Installed() => null;

        public Task<PythonRuntimeDescriptor?> InstallAsync(IPythonDownloadConsent consent, CancellationToken ct = default) => throw new NotSupportedException();

        public Task<bool> AllowAsync(PythonDownloadOffer offer, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private readonly KnownPython _python = new();

    private PythonEnvironments Environments() =>
        new(_root, _python, _python, _python, _command, new RuntimeHostSystem(), NullLogger<PythonEnvironments>.Instance);

    private PythonCommandResult MakeFolder(IReadOnlyList<string> arguments)
    {
        Directory.CreateDirectory(arguments[^1]);
        File.WriteAllText(Path.Combine(arguments[^1], "pyvenv.cfg"), "home = /python/bin");
        return new PythonCommandResult(0, string.Empty, string.Empty);
    }

    [Fact]
    public async Task A_new_environment_is_listed_used_and_removed_with_its_folder()
    {
        _command.Answer = MakeFolder;
        var environments = Environments();

        var made = (await environments.CreateAsync(" Data ", _python, TestContext.Current.CancellationToken)).Environment!;

        Assert.Equal(("Data", Path.Combine(_root, "Data"), true), (made.Name, made.Folder, made.IsManaged));
        Assert.Equal(made.Folder, made.Runtime.VirtualEnvironmentPath);
        Assert.Equal(["-I", "-m", "venv", made.Folder], _command.Calls.Single());
        Assert.Equal(made, Assert.Single(environments.Managed()));
        Assert.Equal(PythonEnvironmentProblem.NameTaken, (await environments.CreateAsync("Data", _python, TestContext.Current.CancellationToken)).Problem);
        Assert.True(environments.Remove(made));
        Assert.False(Directory.Exists(made.Folder));
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    public async Task A_name_never_leaves_the_folder_of_the_environments(string name)
    {
        Assert.Equal(PythonEnvironmentProblem.InvalidName, (await Environments().CreateAsync(name, _python, TestContext.Current.CancellationToken)).Problem);
        Assert.Empty(_command.Calls);
    }

    [Fact]
    public async Task A_cancelled_or_failed_creation_leaves_nothing_behind()
    {
        using var cancel = new CancellationTokenSource();
        _command.Answer = arguments =>
        {
            cancel.Cancel();
            return MakeFolder(arguments);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Environments().CreateAsync("Data", _python, cancel.Token));
        Assert.False(Directory.Exists(Path.Combine(_root, "Data")));

        _command.Answer = _ => new PythonCommandResult(1, string.Empty, "first\nensurepip is not available\n");
        var failed = await Environments().CreateAsync("Data", _python, TestContext.Current.CancellationToken);
        Assert.Equal((PythonEnvironmentProblem.Failed, "ensurepip is not available"), (failed.Problem, failed.Detail));
    }

    [Fact]
    public void An_environment_of_others_is_used_but_never_deleted()
    {
        var folder = Path.Combine(_root + "-elsewhere", "mine");
        MakeFolder([folder]);
        try
        {
            var found = Environments().Inspect(folder).Environment!;
            Assert.False(found.IsManaged);
            Assert.False(Environments().Remove(found));
            Assert.True(Directory.Exists(folder));
            Assert.Equal(PythonEnvironmentProblem.NotAnEnvironment, Environments().Inspect(_root + "-elsewhere").Problem);
        }
        finally
        {
            Directory.Delete(_root + "-elsewhere", recursive: true);
        }
    }

    [Theory]
    [InlineData("numpy", true)]
    [InlineData("pandas==2.3.1", true)]
    [InlineData("ruamel.yaml >= 0.18, < 1", true)]
    [InlineData("requests[socks]", true)]
    [InlineData("--index-url=http://x", false)]
    [InlineData("-r list.txt", false)]
    [InlineData("numpy pandas", false)]
    [InlineData("git+https://example.org/x", false)]
    [InlineData("pkg @ file:///tmp/x", false)]
    [InlineData("./folder", false)]
    public void Only_package_names_and_versions_reach_pip(string requirement, bool valid) =>
        Assert.Equal(valid, new PythonPackageRequirement().IsValid(requirement));

    [Theory]
    [InlineData("WARNING: Retrying: Failed to establish a new connection\nERROR: No matching distribution found for x", PythonPackageProblem.Offline)]
    [InlineData("ERROR: No matching distribution found for x", PythonPackageProblem.NotFound)]
    [InlineData("ERROR: Could not install packages due to an OSError: No space left on device", PythonPackageProblem.NoSpace)]
    [InlineData("ERROR: something else", PythonPackageProblem.Failed)]
    public async Task A_failed_install_names_its_cause(string errors, PythonPackageProblem problem)
    {
        _command.Answer = _ => new PythonCommandResult(1, string.Empty, errors);
        var packages = new PythonPackages(_command, new PythonPackageRequirement(), NullLogger<PythonPackages>.Instance);

        Assert.Equal(problem, (await packages.InstallAsync(new PythonEnvironment("e", _root, Runtime, true), "x", ct: TestContext.Current.CancellationToken)).Problem);
        Assert.Contains("--only-binary", _command.Calls.Single());
    }

    [Fact]
    public async Task Packages_are_read_from_the_list_of_pip()
    {
        _command.Answer = _ => new PythonCommandResult(0, """[{"name":"pip","version":"25.0"},{"name":"numpy","version":"2.3"}]""", string.Empty);
        var packages = new PythonPackages(_command, new PythonPackageRequirement(), NullLogger<PythonPackages>.Instance);

        Assert.Equal([new PythonPackage("numpy", "2.3"), new PythonPackage("pip", "25.0")],
            await packages.ListAsync(new PythonEnvironment("e", _root, Runtime, true), TestContext.Current.CancellationToken));
    }
}
