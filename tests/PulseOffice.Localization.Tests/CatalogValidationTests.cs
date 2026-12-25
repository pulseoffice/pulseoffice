using System.Diagnostics;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class CatalogValidationTests
{
    [Fact]
    public async Task Every_catalog_passes_the_translation_checks()
    {
        var script = Path.Combine(Root(), "tools", "translations", "translations.py");
        var (code, output) = await Run(script, "validate", "--quiet");

        Assert.True(code == 0, output);
        Assert.Contains("en: 0 errors", output, StringComparison.Ordinal);
    }

    private static async Task<(int Code, string Output)> Run(params string[] arguments)
    {
        foreach (var python in new[] { "python3", "python" })
        {
            try
            {
                var start = new ProcessStartInfo(python, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
                start.Environment["PYTHONIOENCODING"] = "utf-8";
                using var process = Process.Start(start)!;
                var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
                var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
                return (process.ExitCode, output + await errors);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                continue;
            }
        }
        Assert.Skip("Python is not installed.");
        return default;
    }

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return directory!.FullName;
    }
}
