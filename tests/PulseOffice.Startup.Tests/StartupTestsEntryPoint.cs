using System.Runtime.CompilerServices;

namespace PulseOffice.Startup.Tests;

internal static class StartupTestsEntryPoint
{
    public static int Main(string[] args) =>
        args.Length == 1 && args[0] == StartupCompositionProbe.Argument ? Probe() : RunTests(args);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Probe() => new StartupCompositionProbe().Print(Console.Out);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int RunTests(string[] args) =>
        args.Any(arg => arg == "--server" || arg == "--internal-msbuild-node")
            ? Xunit.Runner.InProc.SystemConsole.TestingPlatform.TestPlatformTestFramework.RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions).GetAwaiter().GetResult()
            : Xunit.Runner.InProc.SystemConsole.ConsoleRunner.Run(args).GetAwaiter().GetResult();
}
