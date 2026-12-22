using System.Globalization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class InterfaceCultureFollowerTests
{
    [Fact]
    public void An_english_interface_on_an_italian_region_formats_numbers_with_a_decimal_point()
    {
        var (thread, fallback) = (CultureInfo.CurrentCulture, CultureInfo.DefaultThreadCurrentCulture);
        try
        {
            var italian = CultureInfo.GetCultureInfo("it-IT");
            var texts = new TextCatalog(UiLanguage.English);
            new InterfaceCultureFollower(new InterfaceCulture(texts, () => italian), texts, new CurrentThreadCulture()).Start();
            Assert.Equal("10.5", 10.5.ToString(CultureInfo.CurrentCulture));

            texts.Use(UiLanguage.Italian);
            Assert.Same(italian, CultureInfo.CurrentCulture);
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = fallback;
            CultureInfo.CurrentCulture = thread;
        }
    }

    private sealed class RecordingThread : IInterfaceThreadCulture
    {
        public List<string> Applied { get; } = [];

        public void Apply(CultureInfo culture) => Applied.Add(culture.Name);
    }

    [Fact]
    public void Every_change_reaches_the_interface_thread_outside_the_flow_that_made_it()
    {
        var (thread, fallback) = (CultureInfo.CurrentCulture, CultureInfo.DefaultThreadCurrentCulture);
        try
        {
            var texts = new TextCatalog(UiLanguage.English);
            var recording = new RecordingThread();
            new InterfaceCultureFollower(new InterfaceCulture(texts, () => CultureInfo.GetCultureInfo("it-IT")), texts, recording).Start();
            texts.Use(UiLanguage.German);

            Assert.Equal(["en-US", "de-DE"], recording.Applied);
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = fallback;
            CultureInfo.CurrentCulture = thread;
        }
    }
}
