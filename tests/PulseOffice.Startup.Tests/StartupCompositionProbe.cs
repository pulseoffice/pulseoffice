using System.Diagnostics;
using Avalonia;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop;
using PulseOffice.Desktop.Composition;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;

namespace PulseOffice.Startup.Tests;

public sealed class StartupCompositionProbe
{
    public const string Argument = "--compose-probe";

    private const string TracedAssembliesVariable = "PULSEOFFICE_TRACE_ASSEMBLIES";

    public int Print(TextWriter output)
    {
        if (Environment.GetEnvironmentVariable(TracedAssembliesVariable) is { Length: > 0 } traced)
            AppDomain.CurrentDomain.AssemblyLoad += (_, load) =>
            {
                if (traced.Split(',').Contains(load.LoadedAssembly.GetName().Name)) Console.Error.WriteLine($"{load.LoadedAssembly.GetName().Name}{Environment.NewLine}{Environment.StackTrace}");
            };
        var session = UiThreadSession.StartNew(typeof(HeadlessStartupApp));
        var loaded = session.Dispatch(() =>
        {
            var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
                .BuildServiceProvider(ServiceConfiguration.StartupProviderOptions);
            var startup = new ShellStartup(provider);
            var (_, window) = startup.ComposeHeadless();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var names = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name ?? string.Empty).ToList();
            startup.Surfaces.Stop();
            window.Close();
            return names;
        }, CancellationToken.None).GetAwaiter().GetResult();
        foreach (var name in loaded.Order(StringComparer.Ordinal)) output.WriteLine(name);
        output.Flush();
        return 0;
    }

    public async Task<IReadOnlySet<string>> RunInChildProcessAsync(CancellationToken cancellationToken)
    {
        var assembly = typeof(StartupCompositionProbe).Assembly.Location;
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (string.IsNullOrEmpty(host))
            host = Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet" ? Environment.ProcessPath! : "dotnet";
        var start = new ProcessStartInfo(host) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add("exec");
        start.ArgumentList.Add(assembly);
        start.ArgumentList.Add(Argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("The composition probe did not start.");
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errors = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);
        if (process.ExitCode != 0) throw new InvalidOperationException($"The composition probe failed ({process.ExitCode}): {await errors}");
        return (await output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
    }
}
