using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class UnattendedSaveFormatTests
{
    [Fact]
    public async Task An_agent_save_keeps_the_office_format_without_asking()
    {
        var unattended = new UnattendedOpening();
        var prompt = new SaveFormatPrompt(null!, null!, null!, null!, unattended);

        using (unattended.Begin(new Dictionary<string, string>()))
            Assert.Equal(SaveFormatChoice.KeepCurrent, await prompt.AskAsync("/tmp/report.docx", TestContext.Current.CancellationToken));
    }
}
