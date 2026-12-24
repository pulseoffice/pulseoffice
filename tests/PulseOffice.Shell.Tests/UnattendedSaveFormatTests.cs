using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class UnattendedSaveFormatTests
{
    [Fact]
    public async Task An_agent_save_keeps_the_office_format_without_asking()
    {
        var unattended = new UnattendedOpening();
        var prompt = new SaveFormatPrompt(null!, null!, null!, null!, null!, unattended, new FixedDefaultSaveFormat(false), null!);

        using (unattended.Begin(new Dictionary<string, string>()))
            Assert.Equal(SaveFormatChoice.KeepCurrent, await prompt.AskAsync("/tmp/report.docx", new PulseOffice.Formats.FidelityReport([]), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task With_office_formats_as_default_an_office_file_is_saved_without_asking()
    {
        var prompt = new SaveFormatPrompt(null!, null!, new DocumentFormatFamily(new FixedDefaultSaveFormat(false)), null!, null!, new UnattendedOpening(), new FixedDefaultSaveFormat(true), null!);

        Assert.Equal(SaveFormatChoice.KeepCurrent, await prompt.AskAsync("/tmp/report.docx", new PulseOffice.Formats.FidelityReport([]), TestContext.Current.CancellationToken));
    }
}
