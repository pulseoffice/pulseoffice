using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Startup;
using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class StartupProgressTests
{
    private sealed class ManualTime : TimeProvider
    {
        public long Now { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Now;
    }

    private sealed class RecordingDisplay : IStartupProgressDisplay
    {
        public List<(double Fraction, StartupStep Step)> Shown { get; } = [];

        public bool Closed { get; private set; }

        public void Show(double fraction, StartupStep step) => Shown.Add((fraction, step));

        public void Close() => Closed = true;
    }

    private static readonly StartupStepWeight[] Weights =
    [
        new(StartupStep.Services, 100),
        new(StartupStep.Settings, 100),
        new(StartupStep.ShellCommands, 200),
    ];

    [Fact]
    public void Steps_start_where_the_measured_durations_before_them_end()
    {
        var weights = new MeasuredStartupStepWeights(Weights);

        Assert.Equal(0, weights.StartOf(StartupStep.Services));
        Assert.Equal(0.25, weights.StartOf(StartupStep.Settings));
        Assert.Equal(0.5, weights.StartOf(StartupStep.ShellCommands));
    }

    [Fact]
    public void The_recorded_weights_cover_every_step_once()
    {
        Assert.Equal(Enum.GetValues<StartupStep>(), MeasuredStartupStepWeights.Measured.Select(weight => weight.Step));
        Assert.All(MeasuredStartupStepWeights.Measured, weight => Assert.True(weight.Milliseconds > 0));
    }

    [Fact]
    public void Progress_advances_with_each_step_and_closes_the_display_when_finished()
    {
        var display = new RecordingDisplay();
        var time = new ManualTime();
        var progress = new WeightedStartupProgress(new MeasuredStartupStepWeights(Weights), display, time, NullLogger.Instance, 0);

        progress.Enter(StartupStep.Services);
        time.Now = 50;
        progress.Enter(StartupStep.Settings);
        progress.Enter(StartupStep.ShellCommands);
        progress.Finish();

        Assert.Equal([0, 0.25, 0.5, 1], display.Shown.Select(shown => shown.Fraction));
        Assert.Equal(StartupStep.ShellCommands, display.Shown[^1].Step);
        Assert.True(display.Closed);
    }

    [Fact]
    public void An_abandoned_startup_closes_the_display()
    {
        var display = new RecordingDisplay();
        var progress = new WeightedStartupProgress(new MeasuredStartupStepWeights(Weights), display, new ManualTime(), NullLogger.Instance, 0);

        progress.Enter(StartupStep.Services);
        progress.Abandon();

        Assert.True(display.Closed);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("off", false)]
    [InlineData(" False ", false)]
    public void The_splash_is_skipped_only_when_the_variable_turns_it_off(string? value, bool shows) =>
        Assert.Equal(shows, new SplashPolicy(value).Shows);

    [Fact]
    public void Theme_and_language_are_read_from_the_settings_file_before_the_services_exist()
    {
        var file = Path.Combine(PulseOffice.Testing.TestTemp.Root, $"pulse-startup-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, """{ "appearance.theme": "dark", "general.language": "de", "other": 3 }""");
        try
        {
            var read = new SettingsFileStartupPreferences(file, "appearance.theme", "general.language").Read();

            Assert.Equal(new StartupPreferences(ThemePreference.Dark, UiLanguage.German), read);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void A_missing_or_broken_settings_file_gives_the_system_defaults()
    {
        var file = Path.Combine(PulseOffice.Testing.TestTemp.Root, $"pulse-startup-{Guid.NewGuid():N}.json");
        var expected = new StartupPreferences(ThemePreference.System, UiLanguage.System);

        Assert.Equal(expected, new SettingsFileStartupPreferences(file, "a", "b").Read());
        File.WriteAllText(file, "{ broken");
        try
        {
            Assert.Equal(expected, new SettingsFileStartupPreferences(file, "a", "b").Read());
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Every_status_line_is_translated_in_the_five_languages()
    {
        var catalog = new TextCatalog(UiLanguage.English);
        var keys = Enum.GetValues<StartupStep>().Select(SplashWindow.StatusKey).Append("startup.version").ToList();

        foreach (var language in new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag)))
        {
            var present = catalog.KeysIn(language).ToHashSet();
            Assert.All(keys, key => Assert.Contains(key, present));
        }
    }
}
