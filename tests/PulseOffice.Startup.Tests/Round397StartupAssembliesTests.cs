using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop;
using PulseOffice.Desktop.Composition;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Fonts;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace PulseOffice.Startup.Tests;

public sealed class HeadlessStartupApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class Round397StartupAssembliesTests
{
    private static readonly string[] Deferred =
    [
        "DocumentFormat.OpenXml",
        "DocumentFormat.OpenXml.Framework",
        "PulseOffice.Data.Sqlite",
        "PulseOffice.Data.PostgreSql",
        "PulseOffice.Data.MySql",
        "PulseOffice.Data.SqlServer",
        "PulseOffice.Data.Odbc",
        "System.Data.Common",
        "PulseOffice.Scripting.JavaScript",
        "PulseOffice.Scripting.Python",
        "PulseOffice.Scripting.CPython",
        "PulseOffice.Remote.Cloud",
        "System.Net.HttpListener",
        "System.Runtime.Numerics",
        "System.Text.Encoding.CodePages",
    ];

    private static readonly string[] AllowedOwn =
    [
        "PulseOffice", "PulseOffice.Agent", "PulseOffice.Agent.UI", "PulseOffice.Charts", "PulseOffice.Data", "PulseOffice.Data.UI",
        "PulseOffice.Diagnostics", "PulseOffice.Document", "PulseOffice.Document.Commands", "PulseOffice.Document.Data", "PulseOffice.Documents",
        "PulseOffice.Documents.Layout", "PulseOffice.Documents.UI", "PulseOffice.Drawing", "PulseOffice.Drawing.Printing", "PulseOffice.Exchange",
        "PulseOffice.Formats", "PulseOffice.Formats.Interchange", "PulseOffice.Formats.Odf", "PulseOffice.Formats.OpenXml", "PulseOffice.Formats.Package",
        "PulseOffice.Formats.Pdf", "PulseOffice.Formats.Rasterizing", "PulseOffice.Formulas", "PulseOffice.Formulas.Editor", "PulseOffice.Foundation",
        "PulseOffice.Localization", "PulseOffice.Platform", "PulseOffice.Platform.Linux", "PulseOffice.Platform.MacOS", "PulseOffice.Platform.Windows",
        "PulseOffice.Presentations", "PulseOffice.Presentations.UI", "PulseOffice.Printing", "PulseOffice.Remote", "PulseOffice.Remote.UI",
        "PulseOffice.Scripting", "PulseOffice.Scripting.Editor", "PulseOffice.Security", "PulseOffice.Settings", "PulseOffice.Sheets",
        "PulseOffice.Sheets.Engine", "PulseOffice.Sheets.Pivot", "PulseOffice.Sheets.Printing", "PulseOffice.Sheets.Queries", "PulseOffice.Sheets.UI",
        "PulseOffice.Shell", "PulseOffice.Text", "PulseOffice.Text.Rich", "PulseOffice.Text.Spelling", "PulseOffice.Text.Spelling.Hunspell",
        "PulseOffice.Typography", "PulseOffice.Typography.Shaping", "PulseOffice.UI", "PulseOffice.UI.Commands", "PulseOffice.UI.Controls",
        "PulseOffice.UI.Embedding", "PulseOffice.UI.Icons", "PulseOffice.Updates", "PulseOffice.Desktop", "PulseOffice.Startup.Tests",
    ];

    [Fact]
    public async Task Composition_up_to_the_first_frame_loads_only_what_the_first_window_needs()
    {
        var runner = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name ?? string.Empty).ToHashSet(StringComparer.Ordinal);
        var session = UiThreadSession.StartNew(typeof(HeadlessStartupApp));
        var loaded = await session.Dispatch(() =>
        {
            var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
                .BuildServiceProvider(ServiceConfiguration.StartupProviderOptions);
            var startup = new ShellStartup(provider);
            var (_, window) = startup.ComposeHeadless();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var names = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name ?? string.Empty).ToHashSet(StringComparer.Ordinal);
            startup.Surfaces.Stop();
            window.Close();
            return names;
        }, TestContext.Current.CancellationToken);

        PulseOffice.Platform.IHostSystem platform = new PulseOffice.Platform.RuntimeHostSystem();
        var foreign = new List<string>();
        if (!platform.IsMacOS) foreign.Add("PulseOffice.Platform.MacOS");
        if (!platform.IsWindows) foreign.Add("PulseOffice.Platform.Windows");
        if (!platform.IsLinux) foreign.Add("PulseOffice.Platform.Linux");

        var early = Deferred.Concat(foreign).Where(name => loaded.Contains(name) && !runner.Contains(name)).ToList();
        Assert.Empty(early);
        var unexpected = loaded.Where(name => name.StartsWith("PulseOffice", StringComparison.Ordinal)).Except(AllowedOwn).Order(StringComparer.Ordinal).ToList();
        Assert.Empty(unexpected);
    }
}
