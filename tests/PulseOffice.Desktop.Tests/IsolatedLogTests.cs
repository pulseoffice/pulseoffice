using PulseOffice.Diagnostics;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class IsolatedLogTests
{
    [Fact]
    public void Con_una_cartella_dati_usa_e_getta_anche_il_registro_ci_finisce_dentro()
    {
        var previous = Environment.GetEnvironmentVariable(LogPaths.DataHomeVariable);
        var home = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulse-isolated-" + Guid.NewGuid().ToString("N"));
        try
        {
            Environment.SetEnvironmentVariable(LogPaths.DataHomeVariable, home);
            Assert.Equal(Path.Combine(home, "logs"), LogPaths.LogDirectory);
            Assert.Equal(PulseOffice.Settings.UserDataPaths.DataHomeVariable, LogPaths.DataHomeVariable);
        }
        finally
        {
            Environment.SetEnvironmentVariable(LogPaths.DataHomeVariable, previous);
        }
    }

    [Fact]
    public void Two_writers_of_one_log_file_do_not_cut_each_other_and_still_roll_by_size()
    {
        var folder = PulseOffice.Testing.TestTemp.CreateFolder("pulse-shared-log-").FullName;
        var previous = Serilog.Log.Logger;
        try
        {
            var options = new LogOptions { Directory = folder, Asynchronous = false, FileSizeLimitBytes = 4096 };
            using (var first = LogConfiguration.Initialize(options))
            using (var second = LogConfiguration.Initialize(options))
            {
                var writers = new[] { first.CreateLogger("first"), second.CreateLogger("second") };
                for (var line = 0; line < 60; line++)
                    Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(writers[line % 2], "<{Line}|{Padding}>", line, new string('x', 20 + line % 7 * 15));
            }

            var files = Directory.GetFiles(folder, "pulseoffice-*.log");
            var whole = files.SelectMany(File.ReadAllLines).Where(text => text.Contains('<')).ToList();
            Assert.True(files.Length > 1);
            Assert.Equal(60, whole.Count);
            Assert.All(whole, text => Assert.Matches(@"^\d{4}-.*\] <\d+\|x+>$", text));
        }
        finally
        {
            Serilog.Log.Logger = previous;
            Directory.Delete(folder, recursive: true);
        }
    }
}
