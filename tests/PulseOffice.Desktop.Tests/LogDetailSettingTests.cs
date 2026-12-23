using PulseOffice.Desktop.Startup;
using PulseOffice.Diagnostics;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class LogDetailSettingTests
{
    [Theory]
    [InlineData("error", LogEventLevel.Error)]
    [InlineData("warning", LogEventLevel.Warning)]
    [InlineData("information", LogEventLevel.Information)]
    [InlineData("debug", LogEventLevel.Debug)]
    [InlineData(null, LogEventLevel.Information)]
    public void The_logging_detail_setting_moves_the_level_switch(string? code, LogEventLevel expected)
    {
        var levelSwitch = new LoggingLevelSwitch(LogEventLevel.Fatal);

        new SwitchedLogDetail(levelSwitch, LogEventLevel.Fatal).Apply(code);

        Assert.Equal(expected, levelSwitch.MinimumLevel);
    }

    [Fact]
    public void A_debug_build_never_logs_less_than_debug_detail()
    {
        var levelSwitch = new LoggingLevelSwitch();

        new SwitchedLogDetail(levelSwitch, LogEventLevel.Debug).Apply("error");

        Assert.Equal(LogEventLevel.Debug, levelSwitch.MinimumLevel);
    }

    [Fact]
    public void The_startup_reader_finds_the_level_in_the_settings_file()
    {
        var file = Path.Combine(PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-log-").FullName, "settings.json");
        File.WriteAllText(file, """{ "diagnostics.logLevel": "debug" }""");
        try
        {
            Assert.Equal("debug", new SettingsFileText(file).Read("diagnostics.logLevel"));
            Assert.Null(new SettingsFileText(file).Read("missing"));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(file)!, recursive: true);
        }
    }
}
